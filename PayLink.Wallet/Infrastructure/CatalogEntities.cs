namespace PayLink.Wallet.Infrastructure;

// Row in table "biller"
public class BillerRecord
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string ProtocolType { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

// Row in table "biller_service"
public class BillerServiceRecord
{
    public Guid Id { get; set; }
    public Guid BillerId { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public bool SupportsInquiry { get; set; }
    public bool IsActive { get; set; } = true;
    public decimal MinAmount { get; set; }
    public decimal MaxAmount { get; set; }

    public string RequiredFields { get; set; } = "";
}


public static class CatalogSeedIds
{
    public static readonly Guid ElectroCo = Guid.Parse("b0000000-0000-0000-0000-000000000001");
    public static readonly Guid AquaCo = Guid.Parse("b0000000-0000-0000-0000-000000000002");
    public static readonly Guid TopUpNet = Guid.Parse("b0000000-0000-0000-0000-000000000003");

    public static readonly Guid NetCo = Guid.Parse("b0000000-0000-0000-0000-000000000004");
    public static readonly Guid ElectricityService = Guid.Parse("5e000000-0000-0000-0000-000000000001");
    public static readonly Guid WaterService = Guid.Parse("5e000000-0000-0000-0000-000000000002");
    public static readonly Guid MobileTopUpService = Guid.Parse("5e000000-0000-0000-0000-000000000003");
    public static readonly Guid InternetService = Guid.Parse("5e000000-0000-0000-0000-000000000004");
}