using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PayLink.Wallet.Infrastructure;

namespace PayLink.API.WalletApi;

public record BillerView(Guid Id, string Code, string Name, string ProtocolType, bool IsActive);

public record ServiceView(
    Guid Id, Guid BillerId, string Name, string Category, bool SupportsInquiry, bool IsActive,
    decimal MinAmount, decimal MaxAmount, string[] RequiredFields);

public record CreateBillerRequest(string Code, string Name, string ProtocolType);
public record UpdateBillerRequest(string Name, string ProtocolType);

public record ServiceRequest(
    string Name, string Category, bool SupportsInquiry, decimal MinAmount, decimal MaxAmount, string[] RequiredFields);

public static class CatalogAdminEndpoints
{
    // Part B: biller catalog lists (customers) and admin management (FR-6, FR-7)
    public static IEndpointRouteBuilder MapCatalogAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var catalog = app.MapGroup("/api/catalog").WithTags("Biller catalog");

        catalog.MapGet("/billers", ListBillers)
            .WithName("ListBillers")
            .WithSummary("All active billers (add ?includeInactive=true to include disabled ones)")
            .Produces(StatusCodes.Status200OK);

        catalog.MapGet("/services", ListServices)
            .WithName("ListServices")
            .WithSummary("All active services with the input fields each one requires")
            .Produces(StatusCodes.Status200OK);

        var admin = app.MapGroup("/api/admin/catalog").WithTags("Catalog admin");

        admin.MapPost("/billers", CreateBiller)
            .WithName("AdminCreateBiller")
            .WithSummary("Add a biller (needs the X-Admin-Key header)")
            .Produces(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status409Conflict);

        admin.MapPut("/billers/{billerId:guid}", UpdateBiller)
            .WithName("AdminUpdateBiller")
            .WithSummary("Edit a biller's name and protocol")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        admin.MapPost("/billers/{billerId:guid}/disable",
                (Guid billerId, HttpRequest http, IConfiguration config, WalletDbContext db, IAuditLog audit) =>
                    SetBillerActive(billerId, false, http, config, db, audit))
            .WithName("AdminDisableBiller")
            .WithSummary("Disable a biller (it disappears from the customer list)")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        admin.MapPost("/billers/{billerId:guid}/enable",
                (Guid billerId, HttpRequest http, IConfiguration config, WalletDbContext db, IAuditLog audit) =>
                    SetBillerActive(billerId, true, http, config, db, audit))
            .WithName("AdminEnableBiller")
            .WithSummary("Enable a biller again")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        admin.MapPost("/billers/{billerId:guid}/services", CreateService)
            .WithName("AdminCreateService")
            .WithSummary("Add a service (with min/max amount and required input fields) to a biller")
            .Produces(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        admin.MapPut("/services/{serviceId:guid}", UpdateService)
            .WithName("AdminUpdateService")
            .WithSummary("Edit a service")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        admin.MapPost("/services/{serviceId:guid}/disable",
                (Guid serviceId, HttpRequest http, IConfiguration config, WalletDbContext db, IAuditLog audit) =>
                    SetServiceActive(serviceId, false, http, config, db, audit))
            .WithName("AdminDisableService")
            .WithSummary("Disable a service")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        admin.MapPost("/services/{serviceId:guid}/enable",
                (Guid serviceId, HttpRequest http, IConfiguration config, WalletDbContext db, IAuditLog audit) =>
                    SetServiceActive(serviceId, true, http, config, db, audit))
            .WithName("AdminEnableService")
            .WithSummary("Enable a service again")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> ListBillers(WalletDbContext db, bool? includeInactive)
    {
        var query = db.Billers.AsNoTracking();
        if (includeInactive != true)
            query = query.Where(b => b.IsActive);

        var rows = await query.OrderBy(b => b.Name).ToListAsync();
        return Results.Ok(rows.Select(ToView).ToList());
    }

    private static async Task<IResult> ListServices(WalletDbContext db)
    {
        var rows = await (
            from s in db.BillerServices.AsNoTracking()
            join b in db.Billers.AsNoTracking() on s.BillerId equals b.Id
            where s.IsActive && b.IsActive
            orderby s.Name
            select s).ToListAsync();

        return Results.Ok(rows.Select(ToView).ToList());
    }

    private static async Task<IResult> CreateBiller(
        CreateBillerRequest request, HttpRequest http, IConfiguration config, WalletDbContext db, IAuditLog audit)
    {
        var denied = CheckAdmin(http, config);
        if (denied is not null) return denied;

        var code = (request.Code ?? "").Trim().ToUpperInvariant();
        var name = (request.Name ?? "").Trim();
        var protocol = (request.ProtocolType ?? "").Trim().ToUpperInvariant();

        if (code.Length is 0 or > 30 || name.Length is 0 or > 100 || protocol.Length is 0 or > 20)
            return Error(StatusCodes.Status400BadRequest, "VALIDATION_ERROR");

        if (await db.Billers.AnyAsync(b => b.Code == code))
            return Error(StatusCodes.Status409Conflict, "BILLER_CODE_EXISTS");

        var biller = new BillerRecord { Id = Guid.NewGuid(), Code = code, Name = name, ProtocolType = protocol, IsActive = true };
        db.Billers.Add(biller);
        await db.SaveChangesAsync();

        audit.Record(null, "BILLER_CREATED", "biller", biller.Id.ToString(), $"code={code}");
        return Results.Created($"/api/catalog/billers/{biller.Id}", ToView(biller));
    }

    private static async Task<IResult> UpdateBiller(
        Guid billerId, UpdateBillerRequest request, HttpRequest http, IConfiguration config, WalletDbContext db, IAuditLog audit)
    {
        var denied = CheckAdmin(http, config);
        if (denied is not null) return denied;

        var name = (request.Name ?? "").Trim();
        var protocol = (request.ProtocolType ?? "").Trim().ToUpperInvariant();
        if (name.Length is 0 or > 100 || protocol.Length is 0 or > 20)
            return Error(StatusCodes.Status400BadRequest, "VALIDATION_ERROR");

        var biller = await db.Billers.FirstOrDefaultAsync(b => b.Id == billerId);
        if (biller is null)
            return Error(StatusCodes.Status404NotFound, "BILLER_NOT_FOUND");

        biller.Name = name;
        biller.ProtocolType = protocol;
        await db.SaveChangesAsync();

        audit.Record(null, "BILLER_UPDATED", "biller", biller.Id.ToString(), $"code={biller.Code}");
        return Results.Ok(ToView(biller));
    }

    private static async Task<IResult> SetBillerActive(
        Guid billerId, bool active, HttpRequest http, IConfiguration config, WalletDbContext db, IAuditLog audit)
    {
        var denied = CheckAdmin(http, config);
        if (denied is not null) return denied;

        var biller = await db.Billers.FirstOrDefaultAsync(b => b.Id == billerId);
        if (biller is null)
            return Error(StatusCodes.Status404NotFound, "BILLER_NOT_FOUND");

        biller.IsActive = active;
        await db.SaveChangesAsync();

        audit.Record(null, active ? "BILLER_ENABLED" : "BILLER_DISABLED", "biller", biller.Id.ToString(), $"code={biller.Code}");
        return Results.Ok(ToView(biller));
    }

    private static async Task<IResult> CreateService(
        Guid billerId, ServiceRequest request, HttpRequest http, IConfiguration config, WalletDbContext db, IAuditLog audit)
    {
        var denied = CheckAdmin(http, config);
        if (denied is not null) return denied;

        var clean = CleanService(request);
        if (clean is null)
            return Error(StatusCodes.Status400BadRequest, "VALIDATION_ERROR");

        if (!await db.Billers.AnyAsync(b => b.Id == billerId))
            return Error(StatusCodes.Status404NotFound, "BILLER_NOT_FOUND");

        var service = new BillerServiceRecord
        {
            Id = Guid.NewGuid(),
            BillerId = billerId,
            Name = clean.Value.Name,
            Category = clean.Value.Category,
            SupportsInquiry = request.SupportsInquiry,
            IsActive = true,
            MinAmount = request.MinAmount,
            MaxAmount = request.MaxAmount,
            RequiredFields = clean.Value.Fields
        };
        db.BillerServices.Add(service);
        await db.SaveChangesAsync();

        audit.Record(null, "SERVICE_CREATED", "biller_service", service.Id.ToString(), $"billerId={billerId}; name={service.Name}");
        return Results.Created($"/api/catalog/services/{service.Id}", ToView(service));
    }

    private static async Task<IResult> UpdateService(
        Guid serviceId, ServiceRequest request, HttpRequest http, IConfiguration config, WalletDbContext db, IAuditLog audit)
    {
        var denied = CheckAdmin(http, config);
        if (denied is not null) return denied;

        var clean = CleanService(request);
        if (clean is null)
            return Error(StatusCodes.Status400BadRequest, "VALIDATION_ERROR");

        var service = await db.BillerServices.FirstOrDefaultAsync(s => s.Id == serviceId);
        if (service is null)
            return Error(StatusCodes.Status404NotFound, "SERVICE_NOT_FOUND");

        service.Name = clean.Value.Name;
        service.Category = clean.Value.Category;
        service.SupportsInquiry = request.SupportsInquiry;
        service.MinAmount = request.MinAmount;
        service.MaxAmount = request.MaxAmount;
        service.RequiredFields = clean.Value.Fields;
        await db.SaveChangesAsync();

        audit.Record(null, "SERVICE_UPDATED", "biller_service", service.Id.ToString(), $"name={service.Name}");
        return Results.Ok(ToView(service));
    }

    private static async Task<IResult> SetServiceActive(
        Guid serviceId, bool active, HttpRequest http, IConfiguration config, WalletDbContext db, IAuditLog audit)
    {
        var denied = CheckAdmin(http, config);
        if (denied is not null) return denied;

        var service = await db.BillerServices.FirstOrDefaultAsync(s => s.Id == serviceId);
        if (service is null)
            return Error(StatusCodes.Status404NotFound, "SERVICE_NOT_FOUND");

        service.IsActive = active;
        await db.SaveChangesAsync();

        audit.Record(null, active ? "SERVICE_ENABLED" : "SERVICE_DISABLED", "biller_service", service.Id.ToString(), $"name={service.Name}");
        return Results.Ok(ToView(service));
    }

    // Simple admin protection: the X-Admin-Key header must equal the Admin:ApiKey setting (environment variable Admin__ApiKey).
    // With no key configured, every admin call is refused.
    private static IResult? CheckAdmin(HttpRequest http, IConfiguration config)
    {
        var expected = config["Admin:ApiKey"];
        if (string.IsNullOrWhiteSpace(expected))
            return Error(StatusCodes.Status403Forbidden, "ADMIN_NOT_CONFIGURED");

        var provided = http.Headers["X-Admin-Key"].ToString();
        if (string.IsNullOrEmpty(provided))
            return Error(StatusCodes.Status401Unauthorized, "ADMIN_KEY_REQUIRED");

        var same = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));

        return same ? null : Error(StatusCodes.Status403Forbidden, "ADMIN_KEY_INVALID");
    }

    private static (string Name, string Category, string Fields)? CleanService(ServiceRequest request)
    {
        var name = (request.Name ?? "").Trim();
        var category = (request.Category ?? "").Trim();
        var fields = (request.RequiredFields ?? Array.Empty<string>())
            .Select(f => (f ?? "").Trim())
            .Where(f => f.Length > 0)
            .Distinct()
            .ToArray();

        if (name.Length is 0 or > 100 || category.Length is 0 or > 30) return null;
        if (request.MinAmount <= 0m || request.MaxAmount < request.MinAmount) return null;
        if (fields.Length == 0 || fields.Any(f => f.Contains(','))) return null;

        var joined = string.Join(",", fields);
        return joined.Length > 200 ? null : (name, category, joined);
    }

    private static BillerView ToView(BillerRecord b) =>
        new(b.Id, b.Code, b.Name, b.ProtocolType, b.IsActive);

    private static ServiceView ToView(BillerServiceRecord s) =>
        new(s.Id, s.BillerId, s.Name, s.Category, s.SupportsInquiry, s.IsActive, s.MinAmount, s.MaxAmount,
            s.RequiredFields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static IResult Error(int status, string code) =>
        Results.Json(new { error = code }, statusCode: status);
}