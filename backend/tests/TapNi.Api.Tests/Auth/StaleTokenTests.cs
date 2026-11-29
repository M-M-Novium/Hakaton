using System.Net;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Auth;

/// <summary>
/// Token radnika važi samo dok taj radnik postoji sa istom ustanovom i šalterom. Posle brisanja baze
/// (<c>docker compose down -v</c>) stari token ima ispravan potpis i rok, ali mora dobiti 401 (WebApp tada traži novu
/// prijavu), a ne 500 pri upisu za ustanovu koje više nema.
/// </summary>
public sealed class StaleTokenTests(PostgresServer server)
{
    [Fact]
    public async Task Token_from_a_deleted_database_is_unauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        string oldToken;
        await using (var before = await RunningApi.StartAsync(server, cancellationToken))
        {
            oldToken = await Staff.LoginAsync(before.Client);
        }

        // Nova, prazna baza: seed pravi istu ustanovu i radnika, ali sa novim id-jevima.
        await using var api = await RunningApi.StartAsync(server, cancellationToken, FakeAnalyzerHandler.Analyzing());

        using var me = await Staff.SendAsync(api.Client, HttpMethod.Get, "/api/auth/me", oldToken);
        using var upload = await Staff.UploadTemplateAsync(api.Client, oldToken, TestPdfs.WithFields(TestPdfs.ExampleFieldNames));
        using var fresh = await Staff.SendAsync(api.Client, HttpMethod.Get, "/api/auth/me", await Staff.LoginAsync(api.Client));

        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, upload.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
    }
}
