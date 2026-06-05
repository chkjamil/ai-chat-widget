using AiChatWidget.Api.Services;

namespace AiChatWidget.Api.Data;

/// <summary>
/// Seeds the RAG knowledge base with realistic sample documents.
/// POST /api/rag/seed to trigger, or set Rag:AutoSeedOnEmpty=true in appsettings.json.
/// Replace the Documents list with your own company content.
/// </summary>
public class SeedDataService
{
    private readonly RagService _rag;
    private readonly ILogger<SeedDataService> _logger;

    public SeedDataService(RagService rag, ILogger<SeedDataService> logger)
    {
        _rag = rag;
        _logger = logger;
    }

    public async Task<int> SeedAsync()
    {
        _logger.LogInformation("Seeding sample knowledge base — {Count} documents...", Documents.Length);
        int count = 0;

        foreach (var doc in Documents)
        {
            try
            {
                await _rag.IndexDocumentAsync(doc.Id, doc.Title, doc.Content);
                count++;
                _logger.LogInformation("  ✓ Indexed '{Title}'", doc.Title);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "  ✗ Failed to index '{Title}'", doc.Title);
            }
        }

        _logger.LogInformation("Seeding complete — {Count}/{Total} documents indexed.", count, Documents.Length);
        return count;
    }

    // ════════════════════════════════════════════════════════════════
    // SAMPLE KNOWLEDGE BASE — replace with your own company content
    // ════════════════════════════════════════════════════════════════
    private static readonly SeedDocument[] Documents =
    [
        new("product-overview", "Product Overview",
        """
        What is NovaSuite?

        NovaSuite is a business management platform built for growing companies in manufacturing,
        distribution and professional services. It combines CRM, inventory management,
        order processing, finance and reporting into a single unified system.

        Unlike SaaS alternatives, NovaSuite runs 100% on your own servers — no cloud dependency,
        no per-user SaaS fees, and no data leaving your premises. You own the software licence
        and all your data permanently.

        Core modules:
        - Customer Relationship Management (CRM): track leads, contacts, deals and communication history
        - Inventory and Warehouse Management: real-time stock levels, multi-location support, cycle counting
        - Order Management: sales orders, purchase orders, fulfilment tracking, returns
        - Finance: accounts payable, accounts receivable, general ledger, bank reconciliation
        - Reporting and Dashboards: 80+ built-in reports, customisable KPI dashboards
        - Document Management: attach files, emails and notes to any record

        Who is it for?
        NovaSuite is designed for businesses with 10 to 500 employees that have outgrown spreadsheets
        and entry-level accounting software but do not need enterprise ERP complexity.

        Typical customers include:
        - Manufacturing companies managing bills of materials and production orders
        - Wholesale distributors managing supplier relationships and warehouse operations
        - Professional services firms managing projects, time tracking and billing

        Platform requirements:
        - Windows Server 2019 or later with SQL Server 2019 or later
        - Minimum 16 GB RAM, 8-core CPU for up to 50 concurrent users
        - Modern web browser for the client interface, no desktop app required
        """),

        new("pricing-plans", "Pricing and Plans",
        """
        NovaSuite Pricing

        All plans are perpetual licences. You pay once and own the software.
        Annual Software Assurance covering updates and support is optional from Year 2.

        STARTER PLAN — from $8,500
        - Up to 15 named users
        - Core modules: CRM, Inventory, Order Management, Basic Finance
        - 12 months Software Assurance included
        - Email support, 5-day SLA
        - Self-service onboarding resources
        - Best for small teams replacing spreadsheets

        PROFESSIONAL PLAN — from $22,000
        - Up to 50 named users
        - All modules including advanced Finance and Reporting
        - 12 months Software Assurance included
        - Phone and email support, 2-day SLA
        - 20 hours onboarding assistance included
        - 3 days of data migration support
        - Best for growing businesses with dedicated operations teams

        ENTERPRISE PLAN — custom pricing
        - Unlimited named users
        - All modules plus Manufacturing MRP, BOM management, production scheduling
        - Custom integrations including EDI, third-party WMS, ERP connectors
        - Dedicated account manager
        - 24-hour support SLA
        - Full implementation project included
        - Best for multi-site businesses and manufacturers

        Software Assurance renewal from Year 2:
        - Starter: $1,700 per year
        - Professional: $4,400 per year
        - Enterprise: custom

        Software Assurance includes all major and minor version upgrades, security patches,
        access to the customer portal and knowledge base, and phone and email support.

        Pricing notes:
        - Pricing is per organisation, not per user — no per-seat monthly fees
        - Custom module development quoted separately
        - On-site installation available at $1,500 per day
        - Academic and non-profit discounts of 30% available on request
        - Free trial: 30-day sandbox available for Professional and Enterprise prospects
        """),

        new("implementation-guide", "Implementation and Onboarding",
        """
        What does implementation look like?

        NovaSuite implementations follow a four-phase approach.

        PHASE 1 — DISCOVERY (Weeks 1 to 2)
        Your dedicated implementation consultant conducts a requirements workshop
        to understand your workflows, data structures and go-live priorities.
        Deliverable: signed-off implementation plan and data mapping document.

        PHASE 2 — CONFIGURATION (Weeks 3 to 6)
        The consultant configures NovaSuite to match your business rules:
        - Chart of accounts and financial periods
        - Warehouse locations and bin structures
        - User roles and permission sets
        - Custom fields and document templates
        - Opening balances and master data

        PHASE 3 — DATA MIGRATION AND TESTING (Weeks 7 to 10)
        - Data extracted from your existing system using our migration toolkit
        - Parallel running: test transactions processed in both old and new system
        - User acceptance testing with your team leads
        - Issues logged and resolved before go-live sign-off

        PHASE 4 — GO-LIVE AND HYPERCARE (Weeks 11 to 12)
        - Live cutover on agreed date
        - Consultant available for first week
        - Daily check-ins during first two weeks post go-live
        - Transition to standard support after hypercare period

        Typical timelines:
        - Starter plan: 4 to 6 weeks
        - Professional plan: 8 to 12 weeks
        - Enterprise plan: 16 to 24 weeks

        Training:
        All plans include train-the-trainer sessions. Optional end-user training is available at $600 per day.
        """),

        new("support-policy", "Support Policy and SLAs",
        """
        NovaSuite Support

        How to reach support:
        - Customer portal: support.novasuite.com
        - Email: support@novasuite.com
        - Phone for Professional and Enterprise: +1 800 668 2783, business hours 8am to 6pm ET
        - Emergency line for Enterprise only: available 24 hours a day, 7 days a week

        Response time SLAs measured from ticket submission:

        Starter plan:
        - P1 system down: 1 business day
        - P2 major feature broken: 2 business days
        - P3 minor issue or question: 5 business days

        Professional plan:
        - P1: 4 business hours
        - P2: 1 business day
        - P3: 2 business days

        Enterprise plan:
        - P1: 1 hour, 24 hours a day, 7 days a week
        - P2: 4 business hours
        - P3: 1 business day

        Priority definitions:
        - P1 Critical: System completely unusable, no workaround, all users affected
        - P2 High: Major functionality broken, workaround exists but is painful
        - P3 Medium or Low: Minor issue, cosmetic problem, or how-to question

        Standard support covers defects, performance issues, and guidance on existing features.
        Custom development requests are quoted separately.
        """),

        new("faq", "Frequently Asked Questions",
        """
        Frequently Asked Questions about NovaSuite

        Q: Is NovaSuite really 100% on-premises?
        A: Yes. The application server, database, and all data run on hardware you control.
        We do not require any cloud connectivity. The only outbound connection is an optional
        call to check for software updates, which can be disabled.

        Q: Can I use NovaSuite without an internet connection?
        A: Yes. Once installed, NovaSuite operates entirely on your local network.

        Q: How is NovaSuite licensed?
        A: Perpetual licence. You pay once and own the right to use that version forever.
        Software Assurance gives you access to updates and support and is optional from Year 2.
        If you choose not to renew, your existing version keeps working.

        Q: Is there a free trial?
        A: We offer a guided demo with sample data. A 30-day sandbox environment is available
        for Professional and Enterprise prospects. Contact our sales team to arrange.

        Q: What database does NovaSuite use?
        A: Microsoft SQL Server 2019 or later. SQL Server Express is supported for Starter plan.
        SQL Server Standard or Enterprise is recommended for Professional and Enterprise plans.

        Q: Can multiple sites or warehouses use the same instance?
        A: Yes. NovaSuite supports unlimited warehouse locations and sites under one licence.

        Q: Is there a cloud-hosted option?
        A: Not at this time. Our focus is purely on on-premises deployment.

        Q: How long does a typical implementation take?
        A: Starter 4 to 6 weeks. Professional 8 to 12 weeks. Enterprise 16 to 24 weeks.

        Q: What happens to our data if we stop using NovaSuite?
        A: Your data is in a standard SQL Server database on your own hardware.
        You can export it at any time using our data export toolkit. There is no vendor lock-in.

        Q: What payment methods do you accept?
        A: Bank transfer, credit card, and purchase order NET 30 for qualifying organisations.
        """),

        new("security-compliance", "Security and Compliance",
        """
        NovaSuite Security and Compliance

        Data residency:
        Because NovaSuite is fully on-premises, your data never leaves your infrastructure.
        This makes it suitable for organisations with strict data sovereignty requirements,
        government contracts, healthcare data, and financial services regulations.

        Authentication:
        - Active Directory and LDAP integration for single sign-on with your Windows domain
        - Multi-factor authentication using TOTP and email OTP
        - Session timeout and concurrent login controls
        - Failed login lockout with configurable thresholds

        Authorisation:
        - Role-based access control with fine-grained permissions
        - Field-level security to hide sensitive fields from specific roles
        - Audit trail: every data change logged with user, timestamp and old and new values
        - Segregation of duties controls for finance workflows

        Data protection:
        - Database encryption at rest using SQL Server TDE
        - All browser traffic over TLS 1.2 or higher
        - Passwords hashed with bcrypt, never stored in plain text
        - Sensitive fields such as bank accounts encrypted at the application layer

        Certifications:
        - ISO 27001 certified, certificate available on request
        - GDPR-ready data processing agreement available
        - SOC 2 Type II report available under NDA for Enterprise prospects
        - Designed to support HIPAA technical safeguards, BAA available

        Vulnerability management:
        - Security patches released within 30 days of CVE disclosure for critical issues
        - Responsible disclosure: security@novasuite.com
        """),

        new("integrations", "Integrations and API",
        """
        NovaSuite Integrations

        Built-in integrations available on all plans:
        - Email via SMTP and IMAP to send and log emails from customer and supplier records
        - Microsoft Word and Excel export for any report or list
        - PDF generation for all documents including invoices, purchase orders and delivery notes
        - CSV import and export for bulk data on all master data and transactions

        REST API available on Professional and Enterprise plans:
        NovaSuite exposes a documented REST API over your local network.
        All major entities are available: customers, suppliers, products, orders, invoices, inventory.
        Authentication uses per-user API keys that are revocable.
        Format is JSON. There are no rate limits as it runs on your own hardware.
        Documentation is available in the customer portal after purchase.

        Common integration patterns:
        - E-commerce platforms like Shopify and WooCommerce to sync orders and inventory
        - Shipping carriers including FedEx, UPS and DHL for label printing
        - EDI for Enterprise plan using X12 and EDIFACT document exchange
        - Business intelligence tools: Power BI and Tableau connect directly to SQL Server

        Webhooks available on Enterprise plan:
        Outbound webhooks can be configured to POST events to external systems
        when records are created or updated.

        Custom development:
        Our professional services team can build custom integrations.
        Typical projects cost between $5,000 and $25,000 depending on complexity.
        """),

        new("manufacturing-module", "Manufacturing and MRP Module",
        """
        NovaSuite Manufacturing Module

        The Manufacturing module is included in the Enterprise plan and available
        as an add-on to Professional from $6,500.

        Bill of Materials (BOM):
        - Multi-level BOMs with unlimited nesting
        - BOM versioning with effective dates
        - BOM comparison and where-used reporting
        - Phantom assemblies and sub-assemblies
        - Scrap and yield factors per component

        Material Requirements Planning (MRP):
        - Demand-driven MRP based on sales orders, forecasts and stock levels
        - Explodes multi-level BOMs to calculate net requirements
        - Generates planned purchase orders and work orders automatically
        - Exception-based planning that only flags items requiring attention
        - Re-order point and min-max replenishment as alternatives to MRP

        Work Orders:
        - Create work orders from MRP or manually
        - Issue materials from inventory to work orders
        - Record labour time and machine time
        - Track work-in-progress inventory value
        - Partial completions and scrap reporting

        Production Scheduling:
        - Visual scheduling board with Gantt-style view
        - Capacity planning by work centre
        - Forward and backward scheduling
        - Drag-and-drop rescheduling

        Quality Control:
        - Inspection lots on receipt and production completion
        - Accept, reject or quarantine decisions
        - Non-conformance management with root cause analysis
        - Certificate of conformance generation
        """),
    ];

    private record SeedDocument(string Id, string Title, string Content);
}