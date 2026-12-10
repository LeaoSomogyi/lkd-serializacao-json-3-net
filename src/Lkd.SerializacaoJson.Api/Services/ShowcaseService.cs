using Lkd.SerializacaoJson.Api.Dtos;
using Lkd.SerializacaoJson.Api.Shipping;
using Lkd.SerializacaoJson.Api.Vendor;

namespace Lkd.SerializacaoJson.Api.Services;

/// <summary>
/// Peça 1 — dados FIXOS (sem Mongo) para o <c>GET /api/json/showcase</c>: o mesmo objeto do repo Java, para
/// comparar o JSON byte a byte (semanticamente) entre as stacks.
/// </summary>
public sealed class ShowcaseService
{
    public ShowcaseResponse Get() => new(
        Id: "665f1c2e8a1b2c3d4e5f6a7b",
        Name: "Teclado mecânico",
        Sku: "KB-001",
        Price: 199.90m,                       // o literal guarda a escala: sai 199.90
        DiscountPrice: null,                  // omitido (WhenWritingNull)
        Availability: Availability.LowStock,  // "LOW_STOCK"
        CreatedAt: new DateTime(2026, 12, 11, 12, 0, 0, 123, DateTimeKind.Utc),
        ReleaseDate: new DateOnly(2026, 12, 11),
        Tags: ["periférico", "usb-c"],
        Dimensions: new Dimensions(44.5, 3.8, 13.2),
        Attributes: new Dictionary<string, string>
        {
            ["layout"] = "ABNT2",
            ["switch"] = "brown",
        },
        Shipping:
        [
            new ExpressShipping(Days: 1, Fee: 29.90m),
            new PickupShipping(StoreCode: "SP-01"),
        ],
        Supplier: new VendorInfo
        {
            LegalName = "ACME Periféricos Ltda",
            Country = "BR",
            InternalCode = "ACME-7781",        // nunca aparece no JSON (mix-in)
        });
}
