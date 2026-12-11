using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure;
using ProcureMind.Infrastructure.Identity;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.IntegrationTests.Invoices;

/// <summary>
/// Runs the real invoice service against a disposable SQL Server database, so the
/// workflow rules are exercised through EF Core rather than in-memory doubles.
/// </summary>
public sealed class InvoiceWorkflowFixture : IAsyncLifetime
{
    private readonly string _databaseName = $"ProcureMind_Integration_{Guid.NewGuid():N}";
    private ServiceProvider _provider = null!;

    public Guid AdminUserId { get; } = Guid.NewGuid();

    public Guid VendorId { get; private set; }

    public Guid PurchaseOrderId { get; private set; }

    // A fresh scope per call keeps each service operation on its own DbContext, the way a
    // real request would, instead of tracking entities across test steps.
    public IInvoiceService Invoices =>
        _provider.CreateScope().ServiceProvider.GetRequiredService<IInvoiceService>();

    public IReportsService Reports =>
        _provider.CreateScope().ServiceProvider.GetRequiredService<IReportsService>();

    public IAssistantService Assistant =>
        _provider.CreateScope().ServiceProvider.GetRequiredService<IAssistantService>();

    /// <summary>Builds the assistant for a specific caller so role scoping can be tested.</summary>
    public IAssistantService AssistantAs(Guid userId, params string[] roles)
    {
        var scope = _provider.CreateScope();
        return new ProcureMind.Infrastructure.Procurement.AssistantService(
            scope.ServiceProvider.GetRequiredService<ProcureMindDbContext>(),
            new TestCurrentUser(userId, roles));
    }

    public async Task InitializeAsync()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = BuildConnectionString(_databaseName),
                ["Jwt:Issuer"] = "ProcureMind.IntegrationTests",
                ["Jwt:Audience"] = "ProcureMind.IntegrationTests",
                ["Jwt:SigningKey"] = "integration-tests-only-signing-key-32-chars",
                ["Jwt:AccessTokenMinutes"] = "15",
                ["Jwt:RefreshTokenDays"] = "7",
                ["Frontend:BaseUrl"] = "http://localhost:5173"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddInfrastructure(configuration);

        // Replace the boundary services so the tests do not touch disk or a model.
        services.AddSingleton<IFileStorage, InMemoryFileStorage>();
        services.AddSingleton<IDocumentTextExtractor, NoTextExtractor>();
        services.AddSingleton<IAiJsonExtractor, UnusedAiExtractor>();
        services.AddScoped<ICurrentUser>(_ => new TestCurrentUser(AdminUserId));

        _provider = services.BuildServiceProvider();

        using var scope = _provider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ProcureMindDbContext>();
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.EnsureCreatedAsync();
        await SeedAsync(dbContext);
    }

    public async Task DisposeAsync()
    {
        using (var scope = _provider.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ProcureMindDbContext>();
            await dbContext.Database.EnsureDeletedAsync();
        }

        await _provider.DisposeAsync();
    }

    public string NewInvoiceNumber() => $"INV-TEST-{Guid.NewGuid():N}"[..22].ToUpperInvariant();

    /// <summary>
    /// Adds a document straight to the database, for records the service creates only through
    /// a longer workflow (an approved invoice cast in a foreign currency, for example).
    /// </summary>
    public async Task SeedInvoiceAsync(Invoice invoice)
    {
        using var scope = _provider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ProcureMindDbContext>();
        dbContext.Invoices.Add(invoice);
        await dbContext.SaveChangesAsync();
    }

    public Task<InvoiceDto> UploadAsync(string invoiceNumber) =>
        Invoices.CreateAsync(
            new CreateInvoiceRequest(VendorId, PurchaseOrderId, invoiceNumber, null, null, "INR", null),
            new MemoryStream(Encoding.UTF8.GetBytes("invoice")),
            "invoice.txt",
            "text/plain",
            7);

    public async Task<InvoiceDto> SetSingleLineAsync(
        Guid invoiceId,
        decimal quantity,
        decimal unitPrice)
    {
        var current = await Invoices.GetByIdAsync(invoiceId);
        var total = quantity * unitPrice;

        return await Invoices.UpdateAsync(
            invoiceId,
            new UpdateInvoiceRequest(
                PurchaseOrderId,
                current.InvoiceNumber,
                null,
                null,
                "INR",
                total,
                0m,
                0m,
                total,
                [new InvoiceLineInput(null, "Widget", quantity, unitPrice, 0m, null)],
                null,
                "Integration test correction."));
    }

    private async Task SeedAsync(ProcureMindDbContext dbContext)
    {
        var vendor = new Vendor
        {
            VendorCode = "V-INTEGRATION",
            LegalName = "Integration Test Vendor",
            ContactPerson = "Test Contact",
            Email = "vendor@example.test",
            Country = "IN",
            Status = VendorStatus.Active
        };

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        var department = new Department { Name = "Integration IT", Code = $"IT-{suffix}" };
        var user = new ApplicationUser
        {
            Id = AdminUserId,
            UserName = $"integration-{suffix}@example.test",
            NormalizedUserName = $"INTEGRATION-{suffix}@EXAMPLE.TEST",
            Email = $"integration-{suffix}@example.test",
            NormalizedEmail = $"INTEGRATION-{suffix}@EXAMPLE.TEST",
            FirstName = "Integration",
            LastName = "Admin",
            SecurityStamp = Guid.NewGuid().ToString("N")
        };

        var request = new PurchaseRequest
        {
            RequestNumber = $"PR-INT-{suffix}",
            RequesterId = AdminUserId,
            DepartmentId = department.Id,
            Title = "Integration test request",
            BusinessJustification = "Integration test fixture.",
            CurrencyCode = "INR",
            EstimatedTotal = 1000m,
            RequestedDeliveryDate = today.AddDays(7),
            Status = PurchaseRequestStatus.Approved
        };

        var rfq = new Rfq
        {
            RfqNumber = $"RFQ-INT-{suffix}",
            PurchaseRequestId = request.Id,
            IssueDate = today,
            ClosingDate = today.AddDays(7),
            CurrencyCode = "INR",
            Status = RfqStatus.Issued,
            CreatedByUserId = AdminUserId
        };

        var quotation = new Quotation
        {
            RfqId = rfq.Id,
            VendorId = vendor.Id,
            QuotationDate = today,
            CurrencyCode = "INR",
            Subtotal = 1000m,
            GrandTotal = 1000m,
            Status = QuotationStatus.Received
        };

        var selection = new VendorSelection
        {
            RfqId = rfq.Id,
            SelectedQuotationId = quotation.Id,
            SelectedVendorId = vendor.Id,
            SelectedByUserId = AdminUserId,
            DecisionReason = "Integration test selection.",
            SelectedAtUtc = DateTime.UtcNow
        };

        var order = new PurchaseOrder
        {
            PoNumber = $"PO-INT-{suffix}",
            PurchaseRequestId = request.Id,
            RfqId = rfq.Id,
            VendorId = vendor.Id,
            VendorSelectionId = selection.Id,
            QuotationId = quotation.Id,
            IssueDate = today,
            CurrencyCode = "INR",
            Subtotal = 1000m,
            GrandTotal = 1000m,
            Status = PurchaseOrderStatus.Issued,
            CreatedByUserId = AdminUserId
        };

        var item = new PurchaseOrderItem
        {
            PurchaseOrderId = order.Id,
            Description = "Widget",
            UnitOfMeasure = "Unit",
            Quantity = 10m,
            UnitPrice = 100m,
            TaxRate = 0m,
            Discount = 0m,
            LineTotal = 1000m
        };

        var receipt = new GoodsReceipt
        {
            ReceiptNumber = $"GRN-INT-{Guid.NewGuid():N}"[..14].ToUpperInvariant(),
            PurchaseOrderId = order.Id,
            ReceivedDate = DateOnly.FromDateTime(DateTime.UtcNow),
            ReceivedByUserId = AdminUserId
        };

        receipt.Lines.Add(new GoodsReceiptLine
        {
            GoodsReceiptId = receipt.Id,
            PurchaseOrderItemId = item.Id,
            OrderedQuantity = 10m,
            PreviouslyReceivedQuantity = 0m,
            ReceivedQuantity = 10m,
            DamagedQuantity = 0m,
            RejectedQuantity = 0m,
            AcceptedQuantity = 10m
        });

        order.Items.Add(item);
        order.Receipts.Add(receipt);

        // An older purchase order and payment, outside the assistant's 12-month window.
        // Its selection is superseded so the one-live-selection-per-RFQ rule still holds.
        var oldSelection = new VendorSelection
        {
            RfqId = rfq.Id,
            SelectedQuotationId = quotation.Id,
            SelectedVendorId = vendor.Id,
            SelectedByUserId = AdminUserId,
            DecisionReason = "Superseded integration test selection.",
            SelectedAtUtc = DateTime.UtcNow.AddYears(-2),
            SupersededAtUtc = DateTime.UtcNow.AddYears(-1)
        };

        var oldOrder = new PurchaseOrder
        {
            PoNumber = $"PO-OLD-{suffix}",
            PurchaseRequestId = request.Id,
            RfqId = rfq.Id,
            VendorId = vendor.Id,
            VendorSelectionId = oldSelection.Id,
            QuotationId = quotation.Id,
            IssueDate = today.AddYears(-2),
            CurrencyCode = "INR",
            Subtotal = 500m,
            GrandTotal = 500m,
            Status = PurchaseOrderStatus.Closed,
            CreatedByUserId = AdminUserId
        };

        var oldInvoice = new Invoice
        {
            InvoiceNumber = $"INV-OLD-{suffix}",
            NormalizedInvoiceNumber = $"INVOLD{suffix}",
            VendorId = vendor.Id,
            PurchaseOrderId = oldOrder.Id,
            OriginalFileName = "old-invoice.txt",
            StorageKey = "integration/old-invoice.txt",
            ContentType = "text/plain",
            FileSize = 5,
            InvoiceDate = today.AddYears(-2),
            CurrencyCode = "INR",
            Subtotal = 500m,
            GrandTotal = 500m,
            Status = InvoiceStatus.Paid,
            UploadedByUserId = AdminUserId
        };

        oldInvoice.Payments.Add(new InvoicePayment
        {
            InvoiceId = oldInvoice.Id,
            PaymentReference = "OLD-PAYMENT",
            PaymentDate = today.AddYears(-2),
            Amount = 500m,
            CurrencyCode = "INR",
            RecordedByUserId = AdminUserId
        });

        Invoice CreateInvoice(string tag, decimal amount, InvoiceStatus status, decimal paid)
        {
            var invoice = new Invoice
            {
                InvoiceNumber = $"INV-{tag}-{suffix}",
                NormalizedInvoiceNumber = $"INV{tag}{suffix}",
                VendorId = vendor.Id,
                PurchaseOrderId = order.Id,
                OriginalFileName = $"{tag}.txt",
                StorageKey = $"integration/{tag}.txt",
                ContentType = "text/plain",
                FileSize = 5,
                InvoiceDate = today,
                CurrencyCode = "INR",
                Subtotal = amount,
                GrandTotal = amount,
                Status = status,
                UploadedByUserId = AdminUserId
            };

            if (paid > 0)
            {
                invoice.Payments.Add(new InvoicePayment
                {
                    InvoiceId = invoice.Id,
                    PaymentReference = $"{tag}-PAYMENT",
                    PaymentDate = today,
                    Amount = paid,
                    CurrencyCode = "INR",
                    RecordedByUserId = AdminUserId
                });
            }

            return invoice;
        }

        // Two fully paid invoices and one unpaid invoice against the in-window order.
        var paidInvoiceA = CreateInvoice("PAID-A", 1000m, InvoiceStatus.Paid, 1000m);
        var paidInvoiceB = CreateInvoice("PAID-B", 1000m, InvoiceStatus.Paid, 1000m);
        var unpaidInvoice = CreateInvoice("OPEN", 300m, InvoiceStatus.ApprovedForPayment, 0m);

        dbContext.Departments.Add(department);
        dbContext.Users.Add(user);
        dbContext.Vendors.Add(vendor);
        dbContext.PurchaseRequests.Add(request);
        dbContext.Rfqs.Add(rfq);
        dbContext.Quotations.Add(quotation);
        dbContext.VendorSelections.Add(selection);
        dbContext.PurchaseOrders.Add(order);
        dbContext.VendorSelections.Add(oldSelection);
        dbContext.PurchaseOrders.Add(oldOrder);
        dbContext.Invoices.Add(oldInvoice);
        dbContext.Invoices.Add(paidInvoiceA);
        dbContext.Invoices.Add(paidInvoiceB);
        dbContext.Invoices.Add(unpaidInvoice);
        await dbContext.SaveChangesAsync();

        VendorId = vendor.Id;
        PurchaseOrderId = order.Id;
    }

    private static string BuildConnectionString(string databaseName)
    {
        var template = Environment.GetEnvironmentVariable("PROCUREMIND_TEST_SQL")
            ?? "Server=localhost,1433;Database=@DB@;User Id=sa;"
            + "Password=Your_strong_Password123;TrustServerCertificate=True;Encrypt=False";

        return template.Replace("@DB@", databaseName, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class TestCurrentUser : ICurrentUser
{
    public TestCurrentUser(Guid userId, params string[] roles)
    {
        UserId = userId;
        Roles = roles.Length == 0 ? new[] { RoleNames.Admin } : roles;
    }

    public Guid? UserId { get; }

    public IReadOnlyList<string> Roles { get; }

    public bool IsAuthenticated => true;

    public bool IsInRole(string role) => Roles.Contains(role);
}

internal sealed class InMemoryFileStorage : IFileStorage
{
    private readonly Dictionary<string, byte[]> _files = [];

    public Task StoreAsync(
        string key,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        content.CopyTo(buffer);
        _files[key] = buffer.ToArray();
        return Task.CompletedTask;
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream?>(
            _files.TryGetValue(key, out var bytes) ? new MemoryStream(bytes) : null);

    public bool Exists(string key) => _files.ContainsKey(key);
}

internal sealed class NoTextExtractor : IDocumentTextExtractor
{
    public Task<string> ExtractAsync(
        Stream content,
        string contentType,
        string fileName,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(string.Empty);
}

internal sealed class UnusedAiExtractor : IAiJsonExtractor
{
    public Task<AiExtractionResult> ExtractAsync(
        AiJsonExtractionRequest request,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(
            "The integration tests review invoice data manually; AI extraction is not used.");
}
