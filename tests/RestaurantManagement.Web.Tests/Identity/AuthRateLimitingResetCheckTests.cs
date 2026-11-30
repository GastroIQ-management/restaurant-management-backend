using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using RestaurantManagement.Modules.Identity.Models.Common;
using RestaurantManagement.Modules.Identity.Models.Passwords;
using RestaurantManagement.Modules.Identity.Services.Passwords;
using Shouldly;
using Xunit;

namespace RestaurantManagement.Web.Tests;

/// <summary>The reset-code check shares the reset's rate limit, so checking never gives extra guesses.</summary>
public class AuthRateLimitingResetCheckTests : IDisposable
{
    private const string IpA = "203.0.113.10";

    private readonly AuthApiFactory _factory = new();
    private readonly List<IDisposable> _disposables = new();

    public void Dispose()
    {
        _disposables.ForEach(d => d.Dispose());
        _factory.Dispose();
    }

    // Scenario 17
    [Fact]
    [Trait("Rule", "P36")]
    public async Task ResetAfterCheck_OneRequestAllowedPerWindow_ReturnsTooManyRequests()
    {
        // Arrange: one request per 10 minutes for the reset policy; the reset service is substituted
        var resetService = Substitute.For<IPasswordResetService>();
        resetService.CheckResetCodeAsync(Arg.Any<CheckResetCodeRequest>()).Returns(new MessageResponse { Message = "ResetCodeValid" });
        resetService.ResetPasswordAsync(Arg.Any<ResetPasswordRequest>()).Returns(new MessageResponse { Message = "PasswordReset" });
        var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AuthRateLimit:ResetPassword:PermitLimit"] = "1",
                ["AuthRateLimit:ResetPassword:WindowSeconds"] = "600",
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPasswordResetService>();
                services.AddSingleton(resetService);
            });
        });
        _disposables.Add(factory);
        var client = factory.CreateClient();
        HttpRequestMessage Post(string url, object body)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
            request.Headers.Add(TestRemoteIpStartupFilter.RemoteIpHeader, IpA);
            return request;
        }
        var check = await client.SendAsync(Post("/api/v1/auth/reset-password/check", new { email = "maria@cantinadanonna.com.br", code = "482913" }));

        // Act
        var reset = await client.SendAsync(Post("/api/v1/auth/reset-password", new { email = "maria@cantinadanonna.com.br", code = "482913", newPassword = "Nhoque@Batata2027" }));

        // Assert
        check.StatusCode.ShouldBe(HttpStatusCode.OK, "the first request in the window is allowed");
        reset.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests, "a check and a reset share one limit, so checking never gives extra guesses");
    }
}
