using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Attachments;
using LeavenOps.Api.Modules.Expenses;
using static LeavenOps.Api.Tests.TestClients;

namespace LeavenOps.Api.Tests;

[Collection(ApiCollection.Name)]
public class AttachmentsTests(ApiFactory factory)
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1, 2, 3];
    private static readonly byte[] Pdf = "%PDF-1.4\n%test"u8.ToArray();

    private static MultipartFormDataContent Form(byte[] bytes, string name, string contentType = "image/jpeg")
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", name } };
    }

    private async Task<(HttpClient Admin, Guid ExpenseId)> ExpenseAsync()
    {
        var admin = await factory.LoggedInAdminAsync();
        var categories = await admin.GetFromJsonAsync<List<ExpenseCategoryResponse>>("/api/expense-categories");
        var response = await admin.PostAsJsonAsync("/api/expenses", new RecordExpenseRequest(Guid.NewGuid(), null,
            categories!.First(c => c.IsActive).Id, "Recibo de luz", 300m, null, null, null, null, null, null));
        response.EnsureSuccessStatusCode();
        return (admin, (await response.Content.ReadFromJsonAsync<ExpenseResponse>())!.Id);
    }

    [Fact]
    public async Task A_photo_is_stored_listed_served_and_removed()
    {
        var (admin, expenseId) = await ExpenseAsync();

        var upload = await admin.PostAsync($"/api/expenses/{expenseId}/attachments", Form(Jpeg, "ticket.jpg", "application/octet-stream"));
        var attachment = await upload.Content.ReadFromJsonAsync<AttachmentResponse>();
        var list = await admin.GetFromJsonAsync<List<AttachmentResponse>>($"/api/expenses/{expenseId}/attachments");
        var file = await admin.GetAsync($"/api/attachments/{attachment!.Id}");
        var bytes = await file.Content.ReadAsByteArrayAsync();
        var removed = await admin.DeleteAsync($"/api/attachments/{attachment.Id}");
        var gone = await admin.GetAsync($"/api/attachments/{attachment.Id}");

        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        Assert.Equal(("ticket.jpg", "image/jpeg", (long)Jpeg.Length), (attachment.OriginalName, attachment.ContentType, attachment.SizeBytes));
        Assert.Equal([attachment.Id], list!.Select(a => a.Id));
        Assert.Equal("image/jpeg", file.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Jpeg, bytes);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task A_purchase_takes_a_pdf_receipt()
    {
        var admin = await factory.LoggedInAdminAsync();
        var ingredient = await admin.CreateIngredientAsync();
        var supplier = await admin.CreateSupplierAsync();
        var purchase = await admin.RecordAsync(PurchaseTestData.Request(supplier.Id, PurchaseTestData.DaysAgo(1),
            PurchaseTestData.Line(ingredient.Id, 1, 25, 400)));

        var upload = await admin.PostAsync($"/api/purchases/{purchase.Id}/attachments", Form(Pdf, "factura.pdf", "application/pdf"));

        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        Assert.Equal("application/pdf", (await upload.Content.ReadFromJsonAsync<AttachmentResponse>())!.ContentType);
    }

    [Fact]
    public async Task Other_files_and_unknown_owners_are_rejected()
    {
        var (admin, expenseId) = await ExpenseAsync();

        var html = await admin.PostAsync($"/api/expenses/{expenseId}/attachments", Form("<html>hola</html>"u8.ToArray(), "a.jpg"));
        var big = await admin.PostAsync($"/api/expenses/{expenseId}/attachments", Form([.. Jpeg, .. new byte[Attachment.MaxBytes]], "big.jpg"));
        var unknown = await admin.PostAsync($"/api/expenses/{Guid.NewGuid()}/attachments", Form(Jpeg, "a.jpg"));

        Assert.Equal(["invalid_file_type"], (await html.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["file"]);
        Assert.Equal(["file_too_large"], (await big.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["file"]);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Only_the_admin_reaches_receipts()
    {
        var (admin, expenseId) = await ExpenseAsync();
        var upload = await admin.PostAsync($"/api/expenses/{expenseId}/attachments", Form(Jpeg, "ticket.jpg"));
        var attachment = (await upload.Content.ReadFromJsonAsync<AttachmentResponse>())!;
        var cashier = await factory.LoggedInCashierAsync();
        var anonymous = factory.CreateApiClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.GetAsync($"/api/attachments/{attachment.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/attachments/{attachment.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PostAsync($"/api/expenses/{expenseId}/attachments", Form(Jpeg, "x.jpg"))).StatusCode);
    }
}
