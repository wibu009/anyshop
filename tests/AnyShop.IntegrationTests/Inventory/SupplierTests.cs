using System.Net;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Inventory.Application.GoodsReceipts.GetGoodsReceipt;
using AnyShop.Modules.Inventory.Application.Suppliers;

namespace AnyShop.IntegrationTests.Inventory;

public sealed class SupplierTests(Shop shop) : IClassFixture<Shop>
{
    [Fact]
    public async Task A_receipt_remembers_its_supplier_even_after_the_supplier_is_archived()
    {
        var book = await shop.AddBookAsync();
        var created = await shop.PostAsync("/api/suppliers", new { name = " Penguin ", phone = "", note = "Pays shipping" });
        Assert.Equal(HttpStatusCode.Created, created.Status);
        var supplier = created.Read<SupplierResponse>();
        Assert.Equal(("Penguin", null), (supplier.Name, supplier.Phone));
        Task<Reply> ReceiveAsync() => shop.PostAsync("/api/goods-receipts", new
        {
            id = Guid.NewGuid(), locationId = shop.LocationId, supplierId = supplier.Id, supplierReference = "INV-7",
            lines = new[] { new { variantId = book, quantity = 1, unitCost = 1 } },
        });

        Assert.Equal(("Penguin", "INV-7"), ((await ReceiveAsync()).Read<ReceiptResponse>() is var r ? (r.Supplier, r.SupplierReference) : default));
        await shop.Owner.SendAsync(HttpMethod.Put, $"/api/suppliers/{supplier.Id}", new { name = "Penguin", isArchived = true });

        Assert.Equal(HttpStatusCode.BadRequest, (await ReceiveAsync()).Status);
        Assert.Equal("Penguin", (await shop.GetAsync<List<ReceiptResponse>>("/api/goods-receipts"))[0].Supplier);
        Assert.Equal(HttpStatusCode.BadRequest, (await shop.PostAsync("/api/suppliers", new { name = " " })).Status);
    }
}
