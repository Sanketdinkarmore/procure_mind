using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ProcureMind.Domain.Audit;
using ProcureMind.Domain.Common;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Notifications;
using ProcureMind.Domain.Procurement;
using ProcureMind.Domain.System;
using ProcureMind.Infrastructure.Identity;

namespace ProcureMind.Infrastructure.Persistence;

public class ProcureMindDbContext
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    public ProcureMindDbContext(DbContextOptions<ProcureMindDbContext> options)
        : base(options)
    {
    }

    public DbSet<AppMeta> AppMeta => Set<AppMeta>();

    public DbSet<Department> Departments => Set<Department>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();

    public DbSet<PurchaseRequestItem> PurchaseRequestItems => Set<PurchaseRequestItem>();

    public DbSet<PurchaseRequestStatusHistory> PurchaseRequestStatusHistory => Set<PurchaseRequestStatusHistory>();

    public DbSet<ApprovalRule> ApprovalRules => Set<ApprovalRule>();

    public DbSet<ApprovalRuleStep> ApprovalRuleSteps => Set<ApprovalRuleStep>();

    public DbSet<ApprovalInstance> ApprovalInstances => Set<ApprovalInstance>();

    public DbSet<ApprovalInstanceStep> ApprovalInstanceSteps => Set<ApprovalInstanceStep>();

    public DbSet<ApprovalDecision> ApprovalDecisions => Set<ApprovalDecision>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Vendor> Vendors => Set<Vendor>();

    public DbSet<Rfq> Rfqs => Set<Rfq>();

    public DbSet<RfqItem> RfqItems => Set<RfqItem>();

    public DbSet<RfqVendor> RfqVendors => Set<RfqVendor>();

    public DbSet<RfqCommunication> RfqCommunications => Set<RfqCommunication>();

    public DbSet<RfqDocument> RfqDocuments => Set<RfqDocument>();

    public DbSet<Quotation> Quotations => Set<Quotation>();

    public DbSet<QuotationItem> QuotationItems => Set<QuotationItem>();

    public DbSet<QuotationDocument> QuotationDocuments => Set<QuotationDocument>();

    public DbSet<QuotationExtraction> QuotationExtractions => Set<QuotationExtraction>();

    public DbSet<VendorSelection> VendorSelections => Set<VendorSelection>();

    public DbSet<AiRecommendation> AiRecommendations => Set<AiRecommendation>();

    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();

    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();

    public DbSet<PurchaseOrderRevision> PurchaseOrderRevisions => Set<PurchaseOrderRevision>();

    public DbSet<PurchaseOrderCommunication> PurchaseOrderCommunications => Set<PurchaseOrderCommunication>();

    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();

    public DbSet<InvoiceMatchingResult> InvoiceMatchingResults => Set<InvoiceMatchingResult>();

    public DbSet<InvoiceMatchingDiscrepancy> InvoiceMatchingDiscrepancies => Set<InvoiceMatchingDiscrepancy>();

    public DbSet<InvoiceApproval> InvoiceApprovals => Set<InvoiceApproval>();

    public DbSet<InvoicePayment> InvoicePayments => Set<InvoicePayment>();

    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();

    public DbSet<DepartmentBudget> DepartmentBudgets => Set<DepartmentBudget>();

    public DbSet<EntityAttachment> EntityAttachments => Set<EntityAttachment>();

    public DbSet<ApprovalDelegation> ApprovalDelegations => Set<ApprovalDelegation>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<EmailMessage> EmailMessages => Set<EmailMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppMeta>(entity =>
        {
            entity.ToTable("AppMeta");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Key).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Value).HasMaxLength(512).IsRequired();
            entity.HasIndex(x => x.Key).IsUnique();
        });

        modelBuilder.Entity<Department>(entity =>
        {
            entity.ToTable("Departments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Code).HasMaxLength(50).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("RefreshTokens");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => x.UserId);
        });

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.LastName).HasMaxLength(100).IsRequired();
            entity.HasIndex(x => x.DepartmentId);
        });

        ConfigureProcurement(modelBuilder);
        ConfigureVendors(modelBuilder);
        ConfigureRfqs(modelBuilder);
        ConfigureQuotations(modelBuilder);
        ConfigureQuotationDocuments(modelBuilder);
        ConfigureComparisons(modelBuilder);
        ConfigurePurchaseOrders(modelBuilder);
        ConfigureInvoices(modelBuilder);
        ConfigureNotifications(modelBuilder);
        ConfigureAudit(modelBuilder);
        ConfigureBudgetsAttachmentsAndDelegations(modelBuilder);
    }

    private static void ConfigureBudgetsAttachmentsAndDelegations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DepartmentBudget>(entity =>
        {
            entity.ToTable("DepartmentBudgets");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Notes).HasMaxLength(500);
            entity.HasIndex(x => new { x.DepartmentId, x.FiscalYear, x.CurrencyCode }).IsUnique();

            entity.HasOne<Department>()
                .WithMany()
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EntityAttachment>(entity =>
        {
            entity.ToTable("EntityAttachments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OwnerType).HasMaxLength(40).IsRequired();
            entity.Property(x => x.FileName).HasMaxLength(255).IsRequired();
            entity.Property(x => x.StorageKey).HasMaxLength(400).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Sha256Hash).HasMaxLength(64);
            entity.Property(x => x.Description).HasMaxLength(300);
            entity.Property(x => x.UploadedByName).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.OwnerType, x.OwnerId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<ApprovalDelegation>(entity =>
        {
            entity.ToTable("ApprovalDelegations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Role).HasMaxLength(50);
            entity.Property(x => x.Reason).HasMaxLength(500);
            entity.HasIndex(x => new { x.DelegateUserId, x.StartsOn, x.EndsOn });
            entity.HasIndex(x => x.DelegatorUserId);
        });
    }

    private static void ConfigureProcurement(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PurchaseRequest>(entity =>
        {
            entity.ToTable("PurchaseRequests");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestNumber).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.BusinessJustification).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.EstimatedTotal).HasPrecision(18, 2);
            entity.Property(x => x.Priority)
                .HasConversion(EnumConverters.Priority)
                .HasMaxLength(20);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.RequestStatus)
                .HasMaxLength(40);
            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasIndex(x => x.RequestNumber).IsUnique();
            entity.HasIndex(x => x.RequesterId);
            entity.HasIndex(x => x.DepartmentId);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.CreatedAtUtc);

            entity.HasMany(x => x.Items)
                .WithOne()
                .HasForeignKey(x => x.PurchaseRequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.StatusHistory)
                .WithOne()
                .HasForeignKey(x => x.PurchaseRequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Approvals)
                .WithOne()
                .HasForeignKey(x => x.PurchaseRequestId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PurchaseRequestItem>(entity =>
        {
            entity.ToTable("PurchaseRequestItems");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ItemName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.UnitOfMeasure).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Quantity).HasPrecision(18, 3);
            entity.Property(x => x.EstimatedUnitPrice).HasPrecision(18, 2);
            entity.Property(x => x.EstimatedLineTotal).HasPrecision(18, 2);
            entity.Property(x => x.SpecificationsJson).HasMaxLength(4000);
            entity.HasIndex(x => x.PurchaseRequestId);
        });

        modelBuilder.Entity<PurchaseRequestStatusHistory>(entity =>
        {
            entity.ToTable("PurchaseRequestStatusHistory");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FromStatus).HasConversion(EnumConverters.NullableRequestStatus).HasMaxLength(40);
            entity.Property(x => x.ToStatus).HasConversion(EnumConverters.RequestStatus).HasMaxLength(40);
            entity.Property(x => x.Comment).HasMaxLength(500);
            entity.HasIndex(x => x.PurchaseRequestId);
        });

        modelBuilder.Entity<ApprovalRule>(entity =>
        {
            entity.ToTable("ApprovalRules");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.MinimumAmount).HasPrecision(18, 2);
            entity.Property(x => x.MaximumAmount).HasPrecision(18, 2);
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.HasIndex(x => new { x.IsActive, x.Priority });
            entity.HasIndex(x => x.CurrencyCode);

            entity.HasMany(x => x.Steps)
                .WithOne()
                .HasForeignKey(x => x.ApprovalRuleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ApprovalRuleStep>(entity =>
        {
            entity.ToTable("ApprovalRuleSteps");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequiredRole).HasMaxLength(50).IsRequired();
            entity.Property(x => x.MaximumApproverAmount).HasPrecision(18, 2);
            entity.HasIndex(x => new { x.ApprovalRuleId, x.StepNumber }).IsUnique();
        });

        modelBuilder.Entity<ApprovalInstance>(entity =>
        {
            entity.ToTable("ApprovalInstances");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.InstanceStatus)
                .HasMaxLength(30);
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => x.PurchaseRequestId);
            entity.HasIndex(x => x.Status);

            entity.HasMany(x => x.Steps)
                .WithOne()
                .HasForeignKey(x => x.ApprovalInstanceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Decisions)
                .WithOne()
                .HasForeignKey(x => x.ApprovalInstanceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ApprovalInstanceStep>(entity =>
        {
            entity.ToTable("ApprovalInstanceSteps");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequiredRole).HasMaxLength(50).IsRequired();
            entity.Property(x => x.MaximumApproverAmount).HasPrecision(18, 2);
            entity.HasIndex(x => new { x.ApprovalInstanceId, x.StepNumber }).IsUnique();
        });

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(x => x.NotifyApprovalEmails).HasDefaultValue(true);
            entity.Property(x => x.NotifyOverdueEmails).HasDefaultValue(true);
            entity.Property(x => x.NotifyDailyDigest).HasDefaultValue(true);
        });

        modelBuilder.Entity<ApprovalDecision>(entity =>
        {
            entity.ToTable("ApprovalDecisions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Decision)
                .HasConversion(EnumConverters.Decision)
                .HasMaxLength(30);
            entity.Property(x => x.Comments).HasMaxLength(2000);
            entity.HasIndex(x => x.ApprovalInstanceId);
            entity.HasIndex(x => x.ApproverUserId);
        });
    }

    private static void ConfigureVendors(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Vendor>(entity =>
        {
            entity.ToTable("Vendors");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.VendorCode).HasMaxLength(20).IsRequired();
            entity.Property(x => x.LegalName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.ContactPerson).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(40);
            entity.Property(x => x.Address).HasMaxLength(400);
            entity.Property(x => x.Country).HasMaxLength(100).IsRequired();
            entity.Property(x => x.TaxIdentifier).HasMaxLength(60);
            entity.Property(x => x.PaymentTerms).HasMaxLength(100);
            entity.Property(x => x.Category).HasMaxLength(100);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.VendorStatus)
                .HasMaxLength(20);
            entity.Property(x => x.Notes).HasMaxLength(1000);

            entity.HasIndex(x => x.VendorCode).IsUnique();
            entity.HasIndex(x => x.LegalName);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.Category);
        });
    }

    private static void ConfigureRfqs(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Rfq>(entity =>
        {
            entity.ToTable("Rfqs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RfqNumber).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.RfqStatus)
                .HasMaxLength(30);

            entity.HasIndex(x => x.RfqNumber).IsUnique();
            entity.HasIndex(x => x.PurchaseRequestId);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.ClosingDate);

            entity.HasOne<PurchaseRequest>()
                .WithMany()
                .HasForeignKey(x => x.PurchaseRequestId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(x => x.Items)
                .WithOne()
                .HasForeignKey(x => x.RfqId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Vendors)
                .WithOne()
                .HasForeignKey(x => x.RfqId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Communications)
                .WithOne()
                .HasForeignKey(x => x.RfqId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Documents)
                .WithOne()
                .HasForeignKey(x => x.RfqId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RfqItem>(entity =>
        {
            entity.ToTable("RfqItems");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.UnitOfMeasure).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Quantity).HasPrecision(18, 3);
            entity.Property(x => x.TargetUnitPrice).HasPrecision(18, 2);
            entity.Property(x => x.EstimatedLineTotal).HasPrecision(18, 2);
            entity.HasIndex(x => x.RfqId);

            entity.HasOne<PurchaseRequestItem>()
                .WithMany()
                .HasForeignKey(x => x.SourcePurchaseRequestItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RfqVendor>(entity =>
        {
            entity.ToTable("RfqVendors");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CommunicationStatus)
                .HasConversion(EnumConverters.NullableRfqCommunicationStatus)
                .HasMaxLength(20);
            entity.HasIndex(x => new { x.RfqId, x.VendorId }).IsUnique();

            entity.HasOne<Vendor>()
                .WithMany()
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RfqCommunication>(entity =>
        {
            entity.ToTable("RfqCommunications");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Mode)
                .HasConversion(EnumConverters.RfqCommunicationMode)
                .HasMaxLength(20);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.RfqCommunicationStatus)
                .HasMaxLength(20);
            entity.Property(x => x.Recipient).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Subject).HasMaxLength(300).IsRequired();
            entity.Property(x => x.ProviderMessageId).HasMaxLength(200);
            entity.Property(x => x.LastError).HasMaxLength(1000);
            entity.HasIndex(x => new { x.RfqId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<RfqDocument>(entity =>
        {
            entity.ToTable("RfqDocuments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.StorageKey).HasMaxLength(400).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Sha256Hash).HasMaxLength(64);
            entity.HasIndex(x => x.RfqId);
        });
    }

    private static void ConfigureQuotations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Quotation>(entity =>
        {
            entity.ToTable("Quotations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.QuotationNumber).HasMaxLength(40);
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.PaymentTerms).HasMaxLength(100);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.QuotationStatus)
                .HasMaxLength(30);
            entity.Property(x => x.Subtotal).HasPrecision(18, 2);
            entity.Property(x => x.TaxTotal).HasPrecision(18, 2);
            entity.Property(x => x.DiscountTotal).HasPrecision(18, 2);
            entity.Property(x => x.GrandTotal).HasPrecision(18, 2);
            entity.HasIndex(x => x.RfqId);
            entity.HasIndex(x => x.VendorId);

            entity.HasOne<Rfq>()
                .WithMany()
                .HasForeignKey(x => x.RfqId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<Vendor>()
                .WithMany()
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(x => x.Items)
                .WithOne()
                .HasForeignKey(x => x.QuotationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<QuotationItem>(entity =>
        {
            entity.ToTable("QuotationItems");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Quantity).HasPrecision(18, 3);
            entity.Property(x => x.UnitPrice).HasPrecision(18, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 2);
            entity.Property(x => x.Discount).HasPrecision(18, 2);
            entity.Property(x => x.LineTotal).HasPrecision(18, 2);
            entity.HasIndex(x => x.QuotationId);
        });
    }

    private static void ConfigureQuotationDocuments(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QuotationDocument>(entity =>
        {
            entity.ToTable("QuotationDocuments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
            entity.Property(x => x.StorageKey).HasMaxLength(400).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Sha256Hash).HasMaxLength(64);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.QuotationDocumentStatus)
                .HasMaxLength(30);
            entity.HasIndex(x => new { x.QuotationId, x.CreatedAtUtc });

            entity.HasOne<Quotation>()
                .WithMany()
                .HasForeignKey(x => x.QuotationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<QuotationExtraction>(entity =>
        {
            entity.ToTable("QuotationExtractions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Provider).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(150).IsRequired();
            entity.Property(x => x.PromptVersion).HasMaxLength(50).IsRequired();
            entity.Property(x => x.ExtractionType).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.QuotationExtractionStatus)
                .HasMaxLength(30);
            entity.Property(x => x.ErrorMessage).HasMaxLength(1000);
            entity.Property(x => x.ConfidenceSummary).HasPrecision(4, 2);
            entity.HasIndex(x => new { x.QuotationDocumentId, x.CreatedAtUtc });
            entity.HasIndex(x => x.QuotationId);

            entity.HasOne<QuotationDocument>()
                .WithMany()
                .HasForeignKey(x => x.QuotationDocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureComparisons(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<VendorSelection>(entity =>
        {
            entity.ToTable("VendorSelections");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DecisionReason).HasMaxLength(2000).IsRequired();
            entity.HasIndex(x => x.RfqId);
            entity.HasIndex(x => x.SelectedVendorId);
            entity.HasIndex(x => x.SelectedAtUtc);

            // At most one active (not superseded) selection per RFQ.
            entity.HasIndex(x => x.RfqId)
                .IsUnique()
                .HasFilter("[SupersededAtUtc] IS NULL");

            entity.HasOne<Rfq>()
                .WithMany()
                .HasForeignKey(x => x.RfqId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<Quotation>()
                .WithMany()
                .HasForeignKey(x => x.SelectedQuotationId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Vendor>()
                .WithMany()
                .HasForeignKey(x => x.SelectedVendorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AiRecommendation>(entity =>
        {
            entity.ToTable("AiRecommendations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.AiRecommendationStatus)
                .HasMaxLength(20);
            entity.Property(x => x.Provider).HasMaxLength(50);
            entity.Property(x => x.Model).HasMaxLength(150);
            entity.Property(x => x.PromptVersion).HasMaxLength(50).IsRequired();
            entity.Property(x => x.ErrorMessage).HasMaxLength(1000);
            entity.HasIndex(x => x.RfqId);
            entity.HasIndex(x => new { x.RfqId, x.CreatedAtUtc });
            entity.HasIndex(x => x.Status);

            entity.HasOne<Rfq>()
                .WithMany()
                .HasForeignKey(x => x.RfqId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigurePurchaseOrders(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PurchaseOrder>(entity =>
        {
            entity.ToTable("PurchaseOrders");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PoNumber).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.PaymentTerms).HasMaxLength(100);
            entity.Property(x => x.TermsAndConditions).HasMaxLength(4000);
            entity.Property(x => x.Notes).HasMaxLength(2000);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.PurchaseOrderStatus)
                .HasMaxLength(30);
            entity.Property(x => x.Subtotal).HasPrecision(18, 2);
            entity.Property(x => x.TaxTotal).HasPrecision(18, 2);
            entity.Property(x => x.DiscountTotal).HasPrecision(18, 2);
            entity.Property(x => x.GrandTotal).HasPrecision(18, 2);

            entity.HasIndex(x => x.PoNumber).IsUnique();
            entity.HasIndex(x => x.RfqId);
            entity.HasIndex(x => x.VendorId);
            entity.HasIndex(x => x.PurchaseRequestId);
            entity.HasIndex(x => x.Status);

            // One live purchase order per recorded vendor selection.
            entity.HasIndex(x => x.VendorSelectionId)
                .IsUnique()
                .HasFilter("[Status] <> 'CANCELLED'");

            entity.HasOne<PurchaseRequest>()
                .WithMany()
                .HasForeignKey(x => x.PurchaseRequestId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Rfq>()
                .WithMany()
                .HasForeignKey(x => x.RfqId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Vendor>()
                .WithMany()
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<VendorSelection>()
                .WithMany()
                .HasForeignKey(x => x.VendorSelectionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Quotation>()
                .WithMany()
                .HasForeignKey(x => x.QuotationId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(x => x.Items)
                .WithOne()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Revisions)
                .WithOne()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Communications)
                .WithOne()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Receipts)
                .WithOne()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PurchaseOrderItem>(entity =>
        {
            entity.ToTable("PurchaseOrderItems");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.UnitOfMeasure).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Quantity).HasPrecision(18, 3);
            entity.Property(x => x.UnitPrice).HasPrecision(18, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 2);
            entity.Property(x => x.Discount).HasPrecision(18, 2);
            entity.Property(x => x.LineTotal).HasPrecision(18, 2);
            entity.HasIndex(x => x.PurchaseOrderId);
        });

        modelBuilder.Entity<PurchaseOrderRevision>(entity =>
        {
            entity.ToTable("PurchaseOrderRevisions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            entity.Property(x => x.ChangeSummary).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.SnapshotJson).HasMaxLength(8000).IsRequired();
            entity.HasIndex(x => new { x.PurchaseOrderId, x.RevisionNumber });
        });

        modelBuilder.Entity<PurchaseOrderCommunication>(entity =>
        {
            entity.ToTable("PurchaseOrderCommunications");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Mode)
                .HasConversion(EnumConverters.RfqCommunicationMode)
                .HasMaxLength(20);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.RfqCommunicationStatus)
                .HasMaxLength(20);
            entity.Property(x => x.Recipient).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Subject).HasMaxLength(300).IsRequired();
            entity.Property(x => x.ProviderMessageId).HasMaxLength(200);
            entity.Property(x => x.LastError).HasMaxLength(1000);
            entity.HasIndex(x => new { x.PurchaseOrderId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<GoodsReceipt>(entity =>
        {
            entity.ToTable("GoodsReceipts");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ReceiptNumber).HasMaxLength(40).IsRequired();
            entity.Property(x => x.DeliveryReference).HasMaxLength(100);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.HasIndex(x => x.ReceiptNumber).IsUnique();
            entity.HasIndex(x => new { x.PurchaseOrderId, x.ReceivedDate });

            entity.HasMany(x => x.Lines)
                .WithOne()
                .HasForeignKey(x => x.GoodsReceiptId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GoodsReceiptLine>(entity =>
        {
            entity.ToTable("GoodsReceiptLines");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OrderedQuantity).HasPrecision(18, 3);
            entity.Property(x => x.PreviouslyReceivedQuantity).HasPrecision(18, 3);
            entity.Property(x => x.ReceivedQuantity).HasPrecision(18, 3);
            entity.Property(x => x.DamagedQuantity).HasPrecision(18, 3);
            entity.Property(x => x.RejectedQuantity).HasPrecision(18, 3);
            entity.Property(x => x.AcceptedQuantity).HasPrecision(18, 3);
            entity.HasIndex(x => x.GoodsReceiptId);
            entity.HasIndex(x => x.PurchaseOrderItemId);
        });
    }

    private static void ConfigureInvoices(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.ToTable("Invoices");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.InvoiceNumber).HasMaxLength(100);
            entity.Property(x => x.NormalizedInvoiceNumber).HasMaxLength(100);
            entity.Property(x => x.OriginalFileName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.StorageKey).HasMaxLength(300).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Sha256Hash).HasMaxLength(64);
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(2000);
            entity.Property(x => x.ExtractionProvider).HasMaxLength(50);
            entity.Property(x => x.ExtractionModel).HasMaxLength(100);
            entity.Property(x => x.ExtractionError).HasMaxLength(1000);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.InvoiceStatus)
                .HasMaxLength(30);
            entity.Property(x => x.Subtotal).HasPrecision(18, 2);
            entity.Property(x => x.TaxTotal).HasPrecision(18, 2);
            entity.Property(x => x.DiscountTotal).HasPrecision(18, 2);
            entity.Property(x => x.GrandTotal).HasPrecision(18, 2);

            entity.HasIndex(x => x.VendorId);
            entity.HasIndex(x => x.PurchaseOrderId);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.NormalizedInvoiceNumber);
            entity.HasIndex(x => x.CreatedAtUtc);

            entity.HasMany(x => x.Items)
                .WithOne()
                .HasForeignKey(x => x.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.MatchingResults)
                .WithOne()
                .HasForeignKey(x => x.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Approvals)
                .WithOne()
                .HasForeignKey(x => x.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(x => x.Payments)
                .WithOne()
                .HasForeignKey(x => x.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InvoiceItem>(entity =>
        {
            entity.ToTable("InvoiceItems");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Description).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Quantity).HasPrecision(18, 3);
            entity.Property(x => x.UnitPrice).HasPrecision(18, 2);
            entity.Property(x => x.TaxRate).HasPrecision(9, 2);
            entity.Property(x => x.LineTotal).HasPrecision(18, 2);
            entity.HasIndex(x => x.InvoiceId);
            entity.HasIndex(x => x.PurchaseOrderItemId);
        });

        modelBuilder.Entity<InvoiceMatchingResult>(entity =>
        {
            entity.ToTable("InvoiceMatchingResults");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.InvoiceMatchingStatus)
                .HasMaxLength(30);
            entity.Property(x => x.SummaryJson).IsRequired();
            entity.Property(x => x.ExpectedSubtotal).HasPrecision(18, 2);
            entity.Property(x => x.ExpectedTaxTotal).HasPrecision(18, 2);
            entity.Property(x => x.ExpectedGrandTotal).HasPrecision(18, 2);
            entity.HasIndex(x => x.InvoiceId);
            entity.HasIndex(x => x.PurchaseOrderId);

            entity.HasMany(x => x.Discrepancies)
                .WithOne()
                .HasForeignKey(x => x.MatchingResultId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InvoiceMatchingDiscrepancy>(entity =>
        {
            entity.ToTable("InvoiceMatchingDiscrepancies");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Type)
                .HasConversion(EnumConverters.InvoiceDiscrepancyType)
                .HasMaxLength(30);
            entity.Property(x => x.Severity)
                .HasConversion(EnumConverters.InvoiceDiscrepancySeverity)
                .HasMaxLength(20);
            entity.Property(x => x.ExpectedValue).HasMaxLength(200).IsRequired();
            entity.Property(x => x.ActualValue).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Explanation).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.ResolutionReason).HasMaxLength(500);
            entity.HasIndex(x => x.MatchingResultId);
        });

        modelBuilder.Entity<InvoiceApproval>(entity =>
        {
            entity.ToTable("InvoiceApprovals");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Decision)
                .HasConversion(EnumConverters.InvoiceApprovalDecision)
                .HasMaxLength(20);
            entity.Property(x => x.Comments).HasMaxLength(1000);
            entity.HasIndex(x => x.InvoiceId);
        });

        modelBuilder.Entity<InvoicePayment>(entity =>
        {
            entity.ToTable("InvoicePayments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PaymentReference).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.PaymentMethod).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.InvoicePaymentStatus)
                .HasMaxLength(20);
            entity.HasIndex(x => x.InvoiceId);
        });
    }

    private static void ConfigureNotifications(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Notification>(entity =>
        {
            entity.ToTable("Notifications");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Type).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Body).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.RelatedEntityType).HasMaxLength(100);
            entity.HasIndex(x => new { x.UserId, x.IsRead });
            entity.HasIndex(x => x.CreatedAtUtc);
        });

        modelBuilder.Entity<EmailMessage>(entity =>
        {
            entity.ToTable("EmailMessages");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ToAddress).HasMaxLength(200).IsRequired();
            entity.Property(x => x.ToName).HasMaxLength(150);
            entity.Property(x => x.Subject).HasMaxLength(300).IsRequired();
            entity.Property(x => x.Body).HasMaxLength(8000).IsRequired();
            entity.Property(x => x.Mode)
                .HasConversion(EnumConverters.EmailMode)
                .HasMaxLength(20);
            entity.Property(x => x.Status)
                .HasConversion(EnumConverters.EmailStatus)
                .HasMaxLength(20);
            entity.Property(x => x.RelatedEntityType).HasMaxLength(100);
            entity.Property(x => x.ProviderMessageId).HasMaxLength(200);
            entity.Property(x => x.LastError).HasMaxLength(1000);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.CreatedAtUtc);
        });
    }

    private static void ConfigureAudit(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Action).HasMaxLength(100).IsRequired();
            entity.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
            entity.Property(x => x.CorrelationId).HasMaxLength(100);
            entity.HasIndex(x => x.ActorUserId);
            entity.HasIndex(x => new { x.EntityType, x.EntityId });
            entity.HasIndex(x => x.CreatedAtUtc);
        });
    }

    private static class EnumConverters
    {
        public static readonly ValueConverter<PurchaseRequestStatus, string> RequestStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<PurchaseRequestStatus>(value));

        public static readonly ValueConverter<PurchaseRequestStatus?, string?> NullableRequestStatus = new(
            value => value == null ? null : EnumWire.ToWire(value.Value),
            value => string.IsNullOrWhiteSpace(value) ? null : EnumWire.FromWire<PurchaseRequestStatus>(value));

        public static readonly ValueConverter<PurchaseRequestPriority, string> Priority = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<PurchaseRequestPriority>(value));

        public static readonly ValueConverter<ApprovalInstanceStatus, string> InstanceStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<ApprovalInstanceStatus>(value));

        public static readonly ValueConverter<ApprovalDecisionType, string> Decision = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<ApprovalDecisionType>(value));

        public static readonly ValueConverter<VendorStatus, string> VendorStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<VendorStatus>(value));

        public static readonly ValueConverter<RfqStatus, string> RfqStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<RfqStatus>(value));

        public static readonly ValueConverter<RfqCommunicationMode, string> RfqCommunicationMode = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<RfqCommunicationMode>(value));

        public static readonly ValueConverter<RfqCommunicationStatus, string> RfqCommunicationStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<RfqCommunicationStatus>(value));

        public static readonly ValueConverter<QuotationStatus, string> QuotationStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<QuotationStatus>(value));

        public static readonly ValueConverter<QuotationDocumentStatus, string> QuotationDocumentStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<QuotationDocumentStatus>(value));

        public static readonly ValueConverter<QuotationExtractionStatus, string> QuotationExtractionStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<QuotationExtractionStatus>(value));

        public static readonly ValueConverter<RfqCommunicationStatus?, string?> NullableRfqCommunicationStatus = new(
            value => value == null ? null : EnumWire.ToWire(value.Value),
            value => string.IsNullOrWhiteSpace(value)
                ? null
                : EnumWire.FromWire<RfqCommunicationStatus>(value));

        public static readonly ValueConverter<PurchaseOrderStatus, string> PurchaseOrderStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<PurchaseOrderStatus>(value));

        public static readonly ValueConverter<InvoiceStatus, string> InvoiceStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<InvoiceStatus>(value));

        public static readonly ValueConverter<InvoiceMatchingStatus, string> InvoiceMatchingStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<InvoiceMatchingStatus>(value));

        public static readonly ValueConverter<InvoiceDiscrepancyType, string> InvoiceDiscrepancyType = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<InvoiceDiscrepancyType>(value));

        public static readonly ValueConverter<InvoiceDiscrepancySeverity, string> InvoiceDiscrepancySeverity = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<InvoiceDiscrepancySeverity>(value));

        public static readonly ValueConverter<InvoiceApprovalDecision, string> InvoiceApprovalDecision = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<InvoiceApprovalDecision>(value));

        public static readonly ValueConverter<InvoicePaymentStatus, string> InvoicePaymentStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<InvoicePaymentStatus>(value));

        public static readonly ValueConverter<EmailMode, string> EmailMode = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<EmailMode>(value));

        public static readonly ValueConverter<EmailStatus, string> EmailStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<EmailStatus>(value));

        public static readonly ValueConverter<AiRecommendationStatus, string> AiRecommendationStatus = new(
            value => EnumWire.ToWire(value),
            value => EnumWire.FromWire<AiRecommendationStatus>(value));
    }
}
