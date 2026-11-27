using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Models.Pins;
using RestaurantManagement.Modules.Identity.Models.Sessions;
using RestaurantManagement.Modules.Identity.Services.Pins;
using Shouldly;

namespace RestaurantManagement.Web.Tests;

/// <summary>
/// The <c>PinSignIn</c> limit on both tablet sign-in endpoints (plan 2026-11-26-pin-sign-in, T1 and T2), with the PIN sign-in service
/// substituted so only the limit is under test. The limit is lowered to two requests a minute.
/// </summary>
public class PinSignInRateLimitTests : IDisposable
{
    private readonly AuthApiFactory _factory = new();
    private readonly List<IDisposable> _disposables = new();

    public void Dispose()
    {
        _disposables.ForEach(d => d.Dispose());
        _factory.Dispose();
    }

    private HttpClient CreateClient()
    {
        var service = Substitute.For<IPinSignInService>();
        service.ListMembersAsync(Arg.Any<string?>()).Returns(new PinSignInMembersResponse { LocationName = "Batel" });
        service.LoginAsync(Arg.Any<string?>(), Arg.Any<PinLoginRequest>(), Arg.Any<ClientInfo>())
            .Returns(new SessionResult { Auth = new AuthResponse { FirstName = "Davi" }, RefreshToken = "cGluLXJhdGUtbGltaXQtcmVmcmVzaC10b2tlbg==" });
        var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AuthRateLimit:PinSignIn:PermitLimit"] = "2",
                ["AuthRateLimit:PinSignIn:WindowSeconds"] = "60"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPinSignInService>();
                services.AddSingleton(service);
            });
        });
        _disposables.Add(factory);
        return factory.CreateClient();
    }

    [Theory]
    [InlineData("POST", "/api/v1/auth/pin/members")]
    [InlineData("POST", "/api/v1/auth/pin/login")]
    [Trait("Rule", "T279")]
    public async Task PinSignInEndpoint_RequestsOverTheLimit_Return429(string method, string url)
    {
        // Arrange
        var client = CreateClient();
        HttpRequestMessage Send() => method == "GET"
            ? new HttpRequestMessage(HttpMethod.Get, url)
            : new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(new { userId = Guid.NewGuid(), pin = "4821" }) };
        (await client.SendAsync(Send())).StatusCode.ShouldBe(HttpStatusCode.OK, "the first request is within the limit");
        (await client.SendAsync(Send())).StatusCode.ShouldBe(HttpStatusCode.OK, "the second request is within the limit");

        // Act
        var response = await client.SendAsync(Send());

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests, "the PinSignIn limit stops a flood of guesses from one address");
    }
}
