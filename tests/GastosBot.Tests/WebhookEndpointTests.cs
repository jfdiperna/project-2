using System.Net;
using System.Text;
using GastosBot.Storage;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GastosBot.Tests;

public class WebhookEndpointTests : IClassFixture<WebhookEndpointTests.Factory>
{
    private const string Secret = "secreto-de-prueba";
    private readonly Factory _factory;

    public WebhookEndpointTests(Factory factory) => _factory = factory;

    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseSetting("Bot:UseLocalFakes", "true");
            builder.UseSetting("Bot:WebhookSecret", Secret);
            builder.UseSetting("Bot:AllowedChatIds", "111");
        }
    }

    private static StringContent Update(int updateId, long chatId, string text) => new(
        $$$"""{"update_id":{{{updateId}}},"message":{"message_id":{{{updateId}}},"date":1764900000,"chat":{"id":{{{chatId}}},"type":"private"},"text":"{{{text}}}"}}""",
        Encoding.UTF8, "application/json");

    private async Task<HttpResponseMessage> PostAsync(HttpContent content, string? secret)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/telegram/webhook") { Content = content };
        if (secret is not null) request.Headers.Add("X-Telegram-Bot-Api-Secret-Token", secret);
        return await _factory.CreateClient().SendAsync(request);
    }

    private InMemoryExpenseStore Store => (InMemoryExpenseStore)_factory.Services.GetRequiredService<IExpenseStore>();

    [Fact]
    public async Task Sin_secreto_devuelve_401()
    {
        var response = await PostAsync(Update(100, 111, "almuerzo 12500"), secret: null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Secreto_incorrecto_devuelve_401()
    {
        var response = await PostAsync(Update(101, 111, "almuerzo 12500"), secret: "otro");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Mensaje_valido_carga_una_fila_aunque_llegue_dos_veces()
    {
        var before = Store.Records.Count(r => r.UpdateId == 200);

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(Update(200, 111, "almuerzo 12500"), Secret)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(Update(200, 111, "almuerzo 12500"), Secret)).StatusCode);

        Assert.Equal(before + 1, Store.Records.Count(r => r.UpdateId == 200));
    }

    [Fact]
    public async Task Chat_no_permitido_devuelve_200_sin_cargar()
    {
        var response = await PostAsync(Update(300, 999, "almuerzo 12500"), Secret);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(Store.Records, r => r.UpdateId == 300);
    }
}
