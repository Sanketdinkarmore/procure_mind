using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Audit;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Identity;
using ProcureMind.Infrastructure.Persistence;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace ProcureMind.Infrastructure.Procurement;

/// <summary>
/// Optional demonstration data for reviewers. It is skipped unless
/// <c>DemoData:Enabled</c> is true and a demo password is configured, and it never runs
/// twice: the presence of any <c>DEMO-</c> vendor code is the marker.
///
/// The dataset covers the PRD section 14 scenarios: five departments, five fictional
/// vendors, an RFQ with three quotations, a successful match, a partial delivery, a
/// quantity discrepancy, an overdue invoice, a rejected request and a pending approval.
/// Totals are deterministic so the production smoke test can assert them.
/// </summary>
public static class DemoDataSeeder
{
    private const string MarkerPrefix = "DEMO-";

    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        if (!bool.TryParse(configuration["DemoData:Enabled"], out var enabled) || !enabled)
        {
            return;
        }

        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("DemoDataSeeder");
        var dbContext = provider.GetRequiredService<ProcureMindDbContext>();
        var fileStorage = provider.GetRequiredService<IFileStorage>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();

        // The password is read before the marker check below, so an install that already
        // holds the demo dataset still gets the demo administrator account.
        var password = configuration["DemoData:Password"];
        if (string.IsNullOrWhiteSpace(password))
        {
            // Budgets are still ensured, so an upgraded install gets the spending limits
            // the new checks rely on. No accounts or dataset are created without a password.
            await EnsureBudgetsAsync(dbContext, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogWarning(
                "Demo dataset requested but DemoData:Password is empty; skipping. " +
                "Set DemoData__Password to create the demo accounts.");
            return;
        }

        // Budgets are ensured even on an existing dataset, so an upgraded install gets
        // the spending limits the new checks rely on.
        await EnsureBudgetsAsync(dbContext, cancellationToken);

        // The demo administrator opens the admin screens (users, audit log, AI usage,
        // approval rules, departments) on the shared demo. It uses the demo password only.
        await EnsureUserAsync(
            userManager, "demo.admin@procuremind.local", "Alex", "Morgan", RoleNames.Admin, password);

        if (await dbContext.Vendors.AnyAsync(
                vendor => vendor.VendorCode.StartsWith(MarkerPrefix),
                cancellationToken))
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Demo dataset already present; budgets and demo admin ensured, rest skipped.");
            return;
        }

        var requester = await EnsureUserAsync(userManager, "demo.requester@procuremind.local", "Dana", "Reed", RoleNames.Requester, password);
        var manager = await EnsureUserAsync(userManager, "demo.manager@procuremind.local", "Morgan", "Lee", RoleNames.DepartmentManager, password);
        var procurement = await EnsureUserAsync(userManager, "demo.procurement@procuremind.local", "Priya", "Nair", RoleNames.ProcurementOfficer, password);
        var finance = await EnsureUserAsync(userManager, "demo.finance@procuremind.local", "Farah", "Khan", RoleNames.FinanceOfficer, password);

        var engineering = await EnsureDepartmentAsync(dbContext, "Engineering", "ENG", manager.Id, cancellationToken);
        var design = await EnsureDepartmentAsync(dbContext, "Design", "DES", manager.Id, cancellationToken);
        var financeDepartment = await EnsureDepartmentAsync(dbContext, "Finance", "FIN", manager.Id, cancellationToken);
        var operations = await EnsureDepartmentAsync(dbContext, "Operations", "OPS", manager.Id, cancellationToken);
        var humanResources = await EnsureDepartmentAsync(dbContext, "Human Resources", "HR", manager.Id, cancellationToken);
        var informationTechnology = await EnsureDepartmentAsync(dbContext, "Information Technology", "IT", manager.Id, cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var issuedOn = today.AddDays(-24);
        var invoicedOn = today.AddDays(-9);

        var example = NewVendor("DEMO-EXAMPLE", "Example Technologies", "Ravi Menon", "sales@example-technologies.example", "IT Hardware", procurement.Id);
        var officePro = NewVendor("DEMO-OFFICEPRO", "OfficePro Supplies", "Meera Shah", "orders@officepro.example", "Office Supplies", procurement.Id);
        var prime = NewVendor("DEMO-PRIME", "Prime Electronics", "Asha Iyer", "hello@prime-electronics.example", "IT Hardware", procurement.Id);
        var globalIndustrial = NewVendor("DEMO-GLOBAL", "Global Industrial Systems", "Sam Dsouza", "ops@global-industrial.example", "Networking", procurement.Id);
        var metro = NewVendor("DEMO-METRO", "Metro Business Solutions", "Vikram Rao", "sales@metro-business.example", "Services", procurement.Id);
        dbContext.Vendors.AddRange(example, officePro, prime, globalIndustrial, metro);

        // Approved requests that turn into issued purchase orders.
        var laptopsRequest = NewRequest(
            "PR-2026-1001", requester.Id, engineering.Id,
            "Laptop refresh for engineering", "Replace ageing laptops for the platform team.",
            "Developer machines no longer meet build requirements.",
            PurchaseRequestPriority.High, 12000m, today.AddDays(7), PurchaseRequestStatus.Approved,
            DateTime.UtcNow.AddDays(-30),
            [NewRequestItem("Developer laptop", 10m, "Unit", 1000m),
             NewRequestItem("USB-C docking station", 2m, "Unit", 1000m)]);

        var monitorsRequest = NewRequest(
            "PR-2026-1002", requester.Id, design.Id,
            "Monitors for the design studio", "Two studios need displays for hybrid design reviews.",
            "Current displays do not support colour-accurate review sessions.",
            PurchaseRequestPriority.Normal, 8200m, today.AddDays(4), PurchaseRequestStatus.Approved,
            DateTime.UtcNow.AddDays(-28),
            [NewRequestItem("27-inch monitor", 4m, "Unit", 2000m)]);

        var chairsRequest = NewRequest(
            "PR-2026-1003", requester.Id, operations.Id,
            "Ergonomic chairs for operations", "Replace worn chairs across the operations floor.",
            "Health and safety review flagged twelve unusable chairs.",
            PurchaseRequestPriority.Normal, 36000m, today.AddDays(10), PurchaseRequestStatus.Approved,
            DateTime.UtcNow.AddDays(-26),
            [NewRequestItem("Ergonomic office chair", 12m, "Unit", 2500m)]);

        var networkRequest = NewRequest(
            "PR-2026-1004", requester.Id, informationTechnology.Id,
            "Core network switch refresh", "Replace the end-of-life switch stack in the server room.",
            "The current switches are out of vendor support.",
            PurchaseRequestPriority.High, 18000m, today.AddDays(6), PurchaseRequestStatus.Approved,
            DateTime.UtcNow.AddDays(-25),
            [NewRequestItem("48-port network switch", 5m, "Unit", 3000m)]);

        // A rejected request and a request still waiting for approval, so the approval
        // queue and history are not empty on a fresh demo.
        var desksRequest = NewRequest(
            "PR-2026-1005", requester.Id, humanResources.Id,
            "Height-adjustable desks for HR", "Convert two HR workstations to sit-stand desks.",
            "Occupational health recommendation for two team members.",
            PurchaseRequestPriority.Low, 14000m, today.AddDays(20), PurchaseRequestStatus.Rejected,
            DateTime.UtcNow.AddDays(-21),
            [NewRequestItem("Height-adjustable desk", 2m, "Unit", 7000m)]);

        var workstationRequest = NewRequest(
            "PR-2026-1006", requester.Id, design.Id,
            "Design workstation upgrade", "GPU workstations for the 3D rendering team.",
            "Rendering jobs currently run overnight on outdated hardware.",
            PurchaseRequestPriority.High, 45000m, today.AddDays(15), PurchaseRequestStatus.PendingApproval,
            DateTime.UtcNow.AddDays(-3),
            [NewRequestItem("Rendering workstation", 3m, "Unit", 15000m)]);

        // Sourcing for the four approved requests.
        var laptopsRfq = NewRfq("RFQ-2026-1001", laptopsRequest.Id, issuedOn, "Laptop refresh — three invited suppliers",
            procurement.Id, [example.Id, prime.Id, metro.Id],
            [NewRfqItem("Developer laptop", 10m, "Unit", 1000m),
             NewRfqItem("USB-C docking station", 2m, "Unit", 1000m)]);

        var monitorsRfq = NewRfq("RFQ-2026-1002", monitorsRequest.Id, issuedOn.AddDays(1), "Monitors for the design studio",
            procurement.Id, [prime.Id, metro.Id],
            [NewRfqItem("27-inch monitor", 4m, "Unit", 2000m)]);

        var chairsRfq = NewRfq("RFQ-2026-1003", chairsRequest.Id, issuedOn.AddDays(1), "Ergonomic chairs for operations",
            procurement.Id, [officePro.Id, metro.Id],
            [NewRfqItem("Ergonomic office chair", 12m, "Unit", 2500m)]);

        var networkRfq = NewRfq("RFQ-2026-1004", networkRequest.Id, issuedOn.AddDays(2), "Core network switch refresh",
            procurement.Id, [globalIndustrial.Id],
            [NewRfqItem("48-port network switch", 5m, "Unit", 3000m)]);

        var exampleQuote = NewQuotation(laptopsRfq.Id, example.Id, "Q-EXAMPLE-1001", invoicedOn.AddDays(-12), 11800m, 2124m);
        var primeQuote = NewQuotation(laptopsRfq.Id, prime.Id, "Q-PRIME-1001", invoicedOn.AddDays(-12), 12400m, 2232m);
        var metroQuote = NewQuotation(laptopsRfq.Id, metro.Id, "Q-METRO-1001", invoicedOn.AddDays(-11), 12100m, 2178m);
        exampleQuote.Status = QuotationStatus.Selected;

        var primeMonitorsQuote = NewQuotation(monitorsRfq.Id, prime.Id, "Q-PRIME-1002", issuedOn.AddDays(2), 8000m, 1440m);
        var metroMonitorsQuote = NewQuotation(monitorsRfq.Id, metro.Id, "Q-METRO-1002", issuedOn.AddDays(2), 8600m, 1548m);
        primeMonitorsQuote.Status = QuotationStatus.Selected;

        var officeProChairsQuote = NewQuotation(chairsRfq.Id, officePro.Id, "Q-OFFICEPRO-1003", issuedOn.AddDays(3), 30000m, 5400m);
        var metroChairsQuote = NewQuotation(chairsRfq.Id, metro.Id, "Q-METRO-1003", issuedOn.AddDays(3), 31000m, 5580m);
        officeProChairsQuote.Status = QuotationStatus.Selected;

        var globalNetworkQuote = NewQuotation(networkRfq.Id, globalIndustrial.Id, "Q-GLOBAL-1004", issuedOn.AddDays(4), 15000m, 2700m);
        globalNetworkQuote.Status = QuotationStatus.Selected;

        var laptopsSelection = NewSelection(laptopsRfq.Id, exampleQuote, example.Id, procurement.Id,
            "Lowest compliant quote with 30-day payment terms.");
        var monitorsSelection = NewSelection(monitorsRfq.Id, primeMonitorsQuote, prime.Id, procurement.Id,
            "Lowest price and delivery within four days.");
        var chairsSelection = NewSelection(chairsRfq.Id, officeProChairsQuote, officePro.Id, procurement.Id,
            "Only supplier able to meet the delivery window with the required warranty.");
        var networkSelection = NewSelection(networkRfq.Id, globalNetworkQuote, globalIndustrial.Id, procurement.Id,
            "Sole supported supplier for the existing switch platform.");

        var laptopsPo = NewPurchaseOrder(
            "PO-2026-1001", laptopsRequest.Id, laptopsRfq.Id, example.Id, laptopsSelection.Id, exampleQuote.Id,
            issuedOn, today.AddDays(-6), "Net 30", 11800m, 2124m, PurchaseOrderStatus.FullyReceived,
            procurement.Id, manager.Id,
            [NewPoItem("Developer laptop", 10m, "Unit", 880m),
             NewPoItem("USB-C docking station", 2m, "Unit", 1500m)]);

        var monitorsPo = NewPurchaseOrder(
            "PO-2026-1002", monitorsRequest.Id, monitorsRfq.Id, prime.Id, monitorsSelection.Id, primeMonitorsQuote.Id,
            issuedOn.AddDays(2), today.AddDays(-2), "Net 45", 8000m, 1440m, PurchaseOrderStatus.PartiallyReceived,
            procurement.Id, manager.Id,
            [NewPoItem("27-inch monitor", 4m, "Unit", 2000m)]);

        var chairsPo = NewPurchaseOrder(
            "PO-2026-1003", chairsRequest.Id, chairsRfq.Id, officePro.Id, chairsSelection.Id, officeProChairsQuote.Id,
            issuedOn.AddDays(2), today.AddDays(-1), "Net 30", 30000m, 5400m, PurchaseOrderStatus.FullyReceived,
            procurement.Id, manager.Id,
            [NewPoItem("Ergonomic office chair", 12m, "Unit", 2500m)]);

        var networkPo = NewPurchaseOrder(
            "PO-2026-1004", networkRequest.Id, networkRfq.Id, globalIndustrial.Id, networkSelection.Id, globalNetworkQuote.Id,
            issuedOn.AddDays(4), today.AddDays(-4), "Net 15", 15000m, 2700m, PurchaseOrderStatus.FullyReceived,
            procurement.Id, manager.Id,
            [NewPoItem("48-port network switch", 5m, "Unit", 3000m)]);

        var laptopReceipt = NewReceipt("GRN-2026-1001", laptopsPo.Id, today.AddDays(-7), procurement.Id, laptopsPo.Items);
        var monitorReceipt = NewPartialReceipt(
            "GRN-2026-1002", monitorsPo.Id, today.AddDays(-3), procurement.Id,
            monitorsPo.Items[0], receivedQuantity: 2m);
        var chairReceipt = NewReceipt("GRN-2026-1003", chairsPo.Id, today.AddDays(-2), procurement.Id, chairsPo.Items);
        var networkReceipt = NewReceipt("GRN-2026-1004", networkPo.Id, today.AddDays(-5), procurement.Id, networkPo.Items);

        // Invoice 1: successful match, fully paid.
        var paidInvoice = NewInvoice("INV-2026-1001", example.Id, laptopsPo.Id, invoicedOn, invoicedOn.AddDays(30),
            11800m, 2124m, 13924m, InvoiceStatus.Paid, finance.Id, laptopsPo.Items);
        paidInvoice.ApprovedByUserId = finance.Id;
        paidInvoice.ApprovedAtUtc = DateTime.UtcNow.AddDays(-6);
        paidInvoice.Payments.Add(new InvoicePayment
        {
            InvoiceId = paidInvoice.Id,
            PaymentReference = "PAY-2026-1001",
            PaymentDate = today.AddDays(-3),
            Amount = 13924m,
            CurrencyCode = "INR",
            PaymentMethod = "BankTransfer",
            Status = InvoicePaymentStatus.Recorded,
            RecordedByUserId = finance.Id
        });

        // Invoice 2: bills all four monitors after only two were accepted.
        var partialInvoice = NewInvoice("INV-2026-1002", prime.Id, monitorsPo.Id, invoicedOn, invoicedOn.AddDays(45),
            8000m, 1440m, 9440m, InvoiceStatus.Discrepancy, finance.Id, monitorsPo.Items);

        // Invoice 3: bills ten chairs against an order for twelve.
        var quantityInvoice = NewInvoice("INV-2026-1003", officePro.Id, chairsPo.Id, invoicedOn.AddDays(-1), invoicedOn.AddDays(30),
            25000m, 4500m, 29500m, InvoiceStatus.Discrepancy, finance.Id,
            [NewPoItem("Ergonomic office chair", 10m, "Unit", 2500m)]);

        // Invoice 4: approved but past due and unpaid.
        var overdueInvoice = NewInvoice("INV-2026-1004", globalIndustrial.Id, networkPo.Id, today.AddDays(-25), today.AddDays(-10),
            15000m, 2700m, 17700m, InvoiceStatus.ApprovedForPayment, finance.Id, networkPo.Items);
        overdueInvoice.ApprovedByUserId = finance.Id;
        overdueInvoice.ApprovedAtUtc = DateTime.UtcNow.AddDays(-12);

        var invoices = new[] { paidInvoice, partialInvoice, quantityInvoice, overdueInvoice };
        foreach (var invoice in invoices)
        {
            if (invoice.ApprovedByUserId is not null)
            {
                invoice.Approvals.Add(new InvoiceApproval
                {
                    InvoiceId = invoice.Id,
                    ApproverUserId = invoice.ApprovedByUserId.Value,
                    Decision = InvoiceApprovalDecision.Approved,
                    Comments = "Three-way match verified.",
                    DecidedAtUtc = invoice.ApprovedAtUtc ?? DateTime.UtcNow
                });
            }

            var matching = new InvoiceMatchingResult
            {
                InvoiceId = invoice.Id,
                PurchaseOrderId = invoice.PurchaseOrderId,
                Status = invoice.Status == InvoiceStatus.Discrepancy
                    ? InvoiceMatchingStatus.Discrepancy
                    : InvoiceMatchingStatus.Matched,
                SummaryJson = invoice.Status == InvoiceStatus.Discrepancy
                    ? "{\"demo\":true,\"discrepancies\":1}"
                    : "{\"demo\":true,\"discrepancies\":0}",
                ExpectedSubtotal = invoice.Subtotal,
                ExpectedTaxTotal = invoice.TaxTotal,
                ExpectedGrandTotal = invoice.GrandTotal,
                CalculatedAtUtc = DateTime.UtcNow.AddDays(-5),
                CalculatedByUserId = finance.Id
            };

            invoice.MatchingResults.Add(matching);

            var pdf = BuildInvoicePdf(invoice.InvoiceNumber!, invoice.GrandTotal);
            var key = $"demo/invoices/{invoice.Id}.pdf";
            using var content = new MemoryStream(pdf);
            await fileStorage.StoreAsync(key, content, "application/pdf", cancellationToken);

            invoice.StorageKey = key;
            invoice.FileSize = pdf.Length;
            invoice.Sha256Hash = Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(pdf)).ToLowerInvariant();
            invoice.ExtractedJson = "{\"demo\":true}";
            invoice.ExtractionProvider = "DemoDataSeeder";
        }

        AddDiscrepancy(partialInvoice, InvoiceDiscrepancyType.Quantity, "4", "2",
            InvoiceDiscrepancySeverity.High,
            "Only 2 of 4 monitors were accepted, but the invoice bills all 4.");
        AddDiscrepancy(quantityInvoice, InvoiceDiscrepancyType.Quantity, "12", "10",
            InvoiceDiscrepancySeverity.High,
            "The purchase order covers 12 chairs; the invoice bills 10.");
        AddDiscrepancy(quantityInvoice, InvoiceDiscrepancyType.Total, "35400.00", "29500.00",
            InvoiceDiscrepancySeverity.Medium,
            "Invoice total is lower than the ordered total because fewer units were billed.");

        var approvalRule = await dbContext.ApprovalRules
            .Include(rule => rule.Steps)
            .Where(rule => rule.IsActive
                && rule.MinimumAmount <= workstationRequest.EstimatedTotal
                && (rule.MaximumAmount == null || rule.MaximumAmount >= workstationRequest.EstimatedTotal))
            .OrderBy(rule => rule.Priority)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await dbContext.ApprovalRules
                .Include(rule => rule.Steps)
                .OrderBy(rule => rule.Priority)
                .FirstOrDefaultAsync(cancellationToken);

        ApprovalInstance? pendingApproval = null;
        if (approvalRule is not null)
        {
            pendingApproval = new ApprovalInstance
            {
                PurchaseRequestId = workstationRequest.Id,
                ApprovalRuleId = approvalRule.Id,
                CurrentStep = 1,
                Status = ApprovalInstanceStatus.Pending
            };

            foreach (var step in approvalRule.Steps.OrderBy(step => step.StepNumber))
            {
                pendingApproval.Steps.Add(new ApprovalInstanceStep
                {
                    ApprovalInstanceId = pendingApproval.Id,
                    StepNumber = step.StepNumber,
                    RequiredRole = step.RequiredRole,
                    MaximumApproverAmount = step.MaximumApproverAmount
                });
            }
        }

        dbContext.PurchaseRequests.AddRange(
            laptopsRequest, monitorsRequest, chairsRequest, networkRequest, desksRequest, workstationRequest);
        dbContext.Rfqs.AddRange(laptopsRfq, monitorsRfq, chairsRfq, networkRfq);
        dbContext.Quotations.AddRange(
            exampleQuote, primeQuote, metroQuote,
            primeMonitorsQuote, metroMonitorsQuote,
            officeProChairsQuote, metroChairsQuote,
            globalNetworkQuote);
        dbContext.VendorSelections.AddRange(laptopsSelection, monitorsSelection, chairsSelection, networkSelection);
        dbContext.PurchaseOrders.AddRange(laptopsPo, monitorsPo, chairsPo, networkPo);
        dbContext.GoodsReceipts.AddRange(laptopReceipt, monitorReceipt, chairReceipt, networkReceipt);
        dbContext.Invoices.AddRange(invoices);

        if (pendingApproval is not null)
        {
            dbContext.ApprovalInstances.Add(pendingApproval);
        }

        dbContext.AuditLogs.AddRange(
            DemoAudit(procurement.Id, "PurchaseRequest.Approved", "PurchaseRequest", laptopsRequest.Id, "Demo seed"),
            DemoAudit(manager.Id, "PurchaseRequest.Rejected", "PurchaseRequest", desksRequest.Id, "Budget deferred"),
            DemoAudit(procurement.Id, "PurchaseOrder.Issued", "PurchaseOrder", laptopsPo.Id, "Demo seed"),
            DemoAudit(finance.Id, "Invoice.Matched", "Invoice", paidInvoice.Id, "Demo seed"),
            DemoAudit(finance.Id, "Invoice.PaymentRecorded", "Invoice", paidInvoice.Id, "PAY-2026-1001"));

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Seeded demo dataset: 6 requests, 4 POs, 4 invoices, 4 receipts, 5 vendors, 6 departments, 6 budgets.");
    }

    /// <summary>Gives every department a generous annual demo budget so the check binds."</summary>
    private static async Task EnsureBudgetsAsync(
        ProcureMindDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var year = DateTime.UtcNow.Year;

        var existing = await dbContext.DepartmentBudgets
            .Where(budget => budget.FiscalYear == year)
            .Select(budget => budget.DepartmentId)
            .ToListAsync(cancellationToken);

        var departments = await dbContext.Departments
            .Where(department => department.IsActive)
            .ToListAsync(cancellationToken);

        foreach (var department in departments.Where(department => !existing.Contains(department.Id)))
        {
            dbContext.DepartmentBudgets.Add(new DepartmentBudget
            {
                DepartmentId = department.Id,
                FiscalYear = year,
                CurrencyCode = "INR",
                Amount = 5_000_000m,
                Notes = "Demo annual budget"
            });
        }
    }

    private static async Task<Department> EnsureDepartmentAsync(
        ProcureMindDbContext dbContext,
        string name,
        string code,
        Guid managerId,
        CancellationToken cancellationToken)
    {
        var department = await dbContext.Departments
            .FirstOrDefaultAsync(entity => entity.Code == code, cancellationToken);

        if (department is not null)
        {
            return department;
        }

        department = new Department
        {
            Name = name,
            Code = code,
            ManagerUserId = managerId,
            IsActive = true
        };

        dbContext.Departments.Add(department);
        return department;
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string firstName,
        string lastName,
        string role,
        string password)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FirstName = firstName,
                LastName = lastName,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };

            var created = await userManager.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to create demo user {email}: {string.Join("; ", created.Errors.Select(error => error.Description))}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            var added = await userManager.AddToRoleAsync(user, role);
            if (!added.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to assign {role} to demo user {email}: {string.Join("; ", added.Errors.Select(error => error.Description))}");
            }
        }

        return user;
    }

    private static Vendor NewVendor(
        string code,
        string legalName,
        string contact,
        string email,
        string category,
        Guid createdByUserId) =>
        new()
        {
            VendorCode = code,
            LegalName = legalName,
            ContactPerson = contact,
            Email = email,
            Phone = "+91 90000 10000",
            Address = "Demo address, Bengaluru",
            Country = "India",
            PaymentTerms = "Net 30",
            Category = category,
            Status = VendorStatus.Active,
            CreatedByUserId = createdByUserId,
            Notes = "Fictional vendor created by the demo data seeder."
        };

    private static PurchaseRequest NewRequest(
        string number,
        Guid requesterId,
        Guid departmentId,
        string title,
        string description,
        string justification,
        PurchaseRequestPriority priority,
        decimal estimatedTotal,
        DateOnly requestedDeliveryDate,
        PurchaseRequestStatus status,
        DateTime submittedAtUtc,
        List<PurchaseRequestItem> items) =>
        new()
        {
            RequestNumber = number,
            RequesterId = requesterId,
            DepartmentId = departmentId,
            Title = title,
            Description = description,
            BusinessJustification = justification,
            Priority = priority,
            CurrencyCode = "INR",
            EstimatedTotal = estimatedTotal,
            RequestedDeliveryDate = requestedDeliveryDate,
            Status = status,
            SubmittedAtUtc = submittedAtUtc,
            Items = items
        };

    private static PurchaseRequestItem NewRequestItem(
        string name,
        decimal quantity,
        string unit,
        decimal unitPrice) =>
        new()
        {
            ItemName = name,
            Quantity = quantity,
            UnitOfMeasure = unit,
            EstimatedUnitPrice = unitPrice,
            EstimatedLineTotal = quantity * unitPrice
        };

    private static Rfq NewRfq(
        string number,
        Guid purchaseRequestId,
        DateOnly issueDate,
        string description,
        Guid createdByUserId,
        IReadOnlyList<Guid> vendorIds,
        List<RfqItem> items)
    {
        var rfq = new Rfq
        {
            RfqNumber = number,
            PurchaseRequestId = purchaseRequestId,
            IssueDate = issueDate,
            ClosingDate = issueDate.AddDays(5),
            CurrencyCode = "INR",
            Description = description,
            Status = RfqStatus.Closed,
            CreatedByUserId = createdByUserId,
            IssuedAtUtc = issueDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            Items = items
        };

        foreach (var vendorId in vendorIds)
        {
            rfq.Vendors.Add(new RfqVendor
            {
                VendorId = vendorId,
                ResponseReceivedAtUtc = issueDate.AddDays(4).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
            });
        }

        return rfq;
    }

    private static RfqItem NewRfqItem(
        string description,
        decimal quantity,
        string unit,
        decimal targetUnitPrice) =>
        new()
        {
            Description = description,
            Quantity = quantity,
            UnitOfMeasure = unit,
            TargetUnitPrice = targetUnitPrice,
            EstimatedLineTotal = quantity * targetUnitPrice
        };

    private static Quotation NewQuotation(
        Guid rfqId,
        Guid vendorId,
        string number,
        DateOnly date,
        decimal subtotal,
        decimal tax)
    {
        var quotation = new Quotation
        {
            RfqId = rfqId,
            VendorId = vendorId,
            QuotationNumber = number,
            QuotationDate = date,
            ExpiryDate = date.AddDays(30),
            CurrencyCode = "INR",
            Subtotal = subtotal,
            TaxTotal = tax,
            GrandTotal = subtotal + tax,
            DeliveryDays = 5,
            WarrantyMonths = 12,
            PaymentTerms = "Net 30",
            Status = QuotationStatus.Received
        };

        quotation.Items.Add(new QuotationItem
        {
            QuotationId = quotation.Id,
            Description = "Quoted items as specified",
            Quantity = 1m,
            UnitPrice = subtotal,
            TaxRate = 18m,
            LineTotal = subtotal
        });

        return quotation;
    }

    private static VendorSelection NewSelection(
        Guid rfqId,
        Quotation quotation,
        Guid vendorId,
        Guid selectedByUserId,
        string reason) =>
        new()
        {
            RfqId = rfqId,
            SelectedQuotationId = quotation.Id,
            SelectedVendorId = vendorId,
            SelectedByUserId = selectedByUserId,
            DecisionReason = reason,
            SelectedAtUtc = DateTime.UtcNow.AddDays(-18)
        };

    private static PurchaseOrder NewPurchaseOrder(
        string number,
        Guid purchaseRequestId,
        Guid rfqId,
        Guid vendorId,
        Guid selectionId,
        Guid quotationId,
        DateOnly issueDate,
        DateOnly expectedDeliveryDate,
        string paymentTerms,
        decimal subtotal,
        decimal tax,
        PurchaseOrderStatus status,
        Guid createdByUserId,
        Guid approvedByUserId,
        List<PurchaseOrderItem> items)
    {
        var order = new PurchaseOrder
        {
            PoNumber = number,
            PurchaseRequestId = purchaseRequestId,
            RfqId = rfqId,
            VendorId = vendorId,
            VendorSelectionId = selectionId,
            QuotationId = quotationId,
            IssueDate = issueDate,
            ExpectedDeliveryDate = expectedDeliveryDate,
            CurrencyCode = "INR",
            PaymentTerms = paymentTerms,
            Subtotal = subtotal,
            TaxTotal = tax,
            GrandTotal = subtotal + tax,
            Status = status,
            CreatedByUserId = createdByUserId,
            ApprovedByUserId = approvedByUserId,
            ApprovedAtUtc = DateTime.UtcNow.AddDays(-20),
            IssuedAtUtc = issueDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            Items = items
        };

        return order;
    }

    private static PurchaseOrderItem NewPoItem(
        string description,
        decimal quantity,
        string unit,
        decimal unitPrice) =>
        new()
        {
            Description = description,
            Quantity = quantity,
            UnitOfMeasure = unit,
            UnitPrice = unitPrice,
            TaxRate = 18m,
            LineTotal = quantity * unitPrice
        };

    private static GoodsReceipt NewReceipt(
        string number,
        Guid purchaseOrderId,
        DateOnly receivedOn,
        Guid receivedByUserId,
        List<PurchaseOrderItem> items)
    {
        var receipt = new GoodsReceipt
        {
            ReceiptNumber = number,
            PurchaseOrderId = purchaseOrderId,
            ReceivedDate = receivedOn,
            ReceivedByUserId = receivedByUserId,
            DeliveryReference = $"DO-{number[^4..]}"
        };

        foreach (var item in items)
        {
            receipt.Lines.Add(new GoodsReceiptLine
            {
                GoodsReceiptId = receipt.Id,
                PurchaseOrderItemId = item.Id,
                OrderedQuantity = item.Quantity,
                PreviouslyReceivedQuantity = 0m,
                ReceivedQuantity = item.Quantity,
                AcceptedQuantity = item.Quantity
            });
        }

        return receipt;
    }

    private static GoodsReceipt NewPartialReceipt(
        string number,
        Guid purchaseOrderId,
        DateOnly receivedOn,
        Guid receivedByUserId,
        PurchaseOrderItem item,
        decimal receivedQuantity)
    {
        var receipt = new GoodsReceipt
        {
            ReceiptNumber = number,
            PurchaseOrderId = purchaseOrderId,
            ReceivedDate = receivedOn,
            ReceivedByUserId = receivedByUserId,
            DeliveryReference = $"DO-{number[^4..]}",
            Notes = "Partial delivery; the balance follows next week."
        };

        receipt.Lines.Add(new GoodsReceiptLine
        {
            GoodsReceiptId = receipt.Id,
            PurchaseOrderItemId = item.Id,
            OrderedQuantity = item.Quantity,
            PreviouslyReceivedQuantity = 0m,
            ReceivedQuantity = receivedQuantity,
            AcceptedQuantity = receivedQuantity
        });

        return receipt;
    }

    private static Invoice NewInvoice(
        string number,
        Guid vendorId,
        Guid purchaseOrderId,
        DateOnly invoiceDate,
        DateOnly dueDate,
        decimal subtotal,
        decimal tax,
        decimal grandTotal,
        InvoiceStatus status,
        Guid uploadedByUserId,
        List<PurchaseOrderItem> items)
    {
        var invoice = new Invoice
        {
            InvoiceNumber = number,
            NormalizedInvoiceNumber = InvoiceNumbering.Normalize(number),
            VendorId = vendorId,
            PurchaseOrderId = purchaseOrderId,
            OriginalFileName = $"{number}.pdf",
            ContentType = "application/pdf",
            InvoiceDate = invoiceDate,
            DueDate = dueDate,
            CurrencyCode = "INR",
            Subtotal = subtotal,
            TaxTotal = tax,
            GrandTotal = grandTotal,
            Status = status,
            UploadedByUserId = uploadedByUserId
        };

        foreach (var item in items)
        {
            invoice.Items.Add(new InvoiceItem
            {
                InvoiceId = invoice.Id,
                PurchaseOrderItemId = item.Id,
                Description = item.Description,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                TaxRate = item.TaxRate,
                LineTotal = item.LineTotal
            });
        }

        return invoice;
    }

    private static void AddDiscrepancy(
        Invoice invoice,
        InvoiceDiscrepancyType type,
        string expected,
        string actual,
        InvoiceDiscrepancySeverity severity,
        string explanation)
    {
        var matching = invoice.MatchingResults[0];
        matching.Discrepancies.Add(new InvoiceMatchingDiscrepancy
        {
            MatchingResultId = matching.Id,
            Type = type,
            ExpectedValue = expected,
            ActualValue = actual,
            Severity = severity,
            Explanation = explanation
        });
    }

    private static AuditLog DemoAudit(
        Guid actorUserId,
        string action,
        string entityType,
        Guid entityId,
        string reason) =>
        new()
        {
            ActorUserId = actorUserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Reason = reason,
            CorrelationId = "demo-seed"
        };

    private static byte[] BuildInvoicePdf(string invoiceNumber, decimal total)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(QuestPDF.Helpers.PageSizes.A4);
                page.Margin(48);
                page.DefaultTextStyle(style => style.FontSize(11));

                page.Content().Column(column =>
                {
                    column.Item().Text("ProcureMind AI — demo invoice").FontSize(18).SemiBold();
                    column.Item().PaddingTop(12).Text($"Invoice number: {invoiceNumber}");
                    column.Item().Text($"Grand total: INR {total:N2}");
                    column.Item().PaddingTop(12).Text(
                        "Generated by the demo data seeder. Financial values match the seeded purchase order.");
                });
            });
        }).GeneratePdf();
    }
}
