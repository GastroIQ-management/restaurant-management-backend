using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using RestaurantManagement.Shared.Services.PostalCodes;
using Shouldly;

namespace RestaurantManagement.Shared.Tests.PostalCodes
{
    /// <summary>
    /// The ViaCEP (Brazilian postal-code web service) client, with a stub HTTP handler: no test calls the real service.
    /// All of these describe behaviour that already works (guards); they must keep passing.
    /// </summary>
    public class ViaCepPostalCodeLookupTests
    {
        private const string RuaXvJson = """
            {"cep":"80010-000","logradouro":"Rua XV de Novembro","complemento":"","bairro":"Centro","localidade":"Curitiba","uf":"PR"}
            """;

        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _answer;

            public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) => _answer = answer;

            public List<string> Paths { get; } = new();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Paths.Add(request.RequestUri!.AbsolutePath);
                return Task.FromResult(_answer(request));
            }
        }

        private sealed class ThrowingHandler : HttpMessageHandler
        {
            private readonly Exception _exception;

            public ThrowingHandler(Exception exception) => _exception = exception;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => throw _exception;
        }

        private sealed class CapturingLogger : ILogger<ViaCepPostalCodeLookup>
        {
            public List<string> Messages { get; } = new();

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                Messages.Add(formatter(state, exception));
                if (exception != null)
                    Messages.Add(exception.ToString());
            }
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string body)
            => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

        private static ViaCepPostalCodeLookup CreateSut(HttpMessageHandler handler, CapturingLogger? logger = null)
            => new(new HttpClient(handler) { BaseAddress = new Uri("https://viacep.com.br/") }, logger ?? new CapturingLogger());

        [Theory]
        [InlineData("8001-000")]
        [InlineData("8001A000")]
        [InlineData("800100000")]
        [InlineData("")]
        [Trait("Rule", "SH153")]
        public async Task FindAsync_CepNotEightDigits_IsInvalidAndNothingIsSent(string code)
        {
            // Arrange
            var handler = new StubHandler(_ => Json(HttpStatusCode.OK, RuaXvJson));
            var sut = CreateSut(handler);

            // Act
            var result = await sut.FindAsync("BR", code);

            // Assert
            result.Status.ShouldBe(PostalCodeLookupStatus.Invalid, "a Brazilian CEP has exactly 8 digits, with or without the hyphen");
            handler.Paths.ShouldBeEmpty("a malformed CEP never reaches ViaCEP");
        }

        [Theory]
        [InlineData("BR", "80010-000")]
        [InlineData("BR", "80010000")]
        [InlineData("br", "80010-000")]
        [Trait("Rule", "SH154")]
        public async Task FindAsync_ValidCep_CallsViaCepOnceAndMapsTheAddress(string country, string code)
        {
            // Arrange
            var handler = new StubHandler(_ => Json(HttpStatusCode.OK, RuaXvJson));
            var sut = CreateSut(handler);

            // Act
            var result = await sut.FindAsync(country, code);

            // Assert
            result.Status.ShouldBe(PostalCodeLookupStatus.Found, "a CEP written with or without the hyphen, and a country in any casing, is looked up");
            handler.Paths.ShouldBe(new List<string> { "/ws/80010000/json/" }, customMessage: "ViaCEP is called once, with the digits only");
            result.Address!.Street.ShouldBe("Rua XV de Novembro");
            result.Address.District.ShouldBe("Centro");
            result.Address.City.ShouldBe("Curitiba");
            result.Address.State.ShouldBe("PR");
            result.Address.Country.ShouldBe("BR");
        }

        [Theory]
        [InlineData("""{"erro": true}""")]
        [InlineData("""{"erro": "true"}""")]
        [Trait("Rule", "SH155")]
        public async Task FindAsync_ViaCepSaysErro_IsNotFound(string body)
        {
            // Arrange
            var sut = CreateSut(new StubHandler(_ => Json(HttpStatusCode.OK, body)));

            // Act
            var result = await sut.FindAsync("BR", "99999-999");

            // Assert
            result.Status.ShouldBe(PostalCodeLookupStatus.NotFound, "ViaCEP marks an unknown CEP with erro, as a boolean or as the text \"true\"");
            result.Address.ShouldBeNull();
        }

        [Fact]
        [Trait("Rule", "SH156")]
        public async Task FindAsync_ViaCepTimesOut_IsUnavailable()
        {
            // Arrange
            var sut = CreateSut(new ThrowingHandler(new TaskCanceledException("The request timed out.")));

            // Act
            var result = await sut.FindAsync("BR", "80010-000");

            // Assert
            result.Status.ShouldBe(PostalCodeLookupStatus.Unavailable, "a slow ViaCEP must not fail the request: the person types the address");
        }

        [Theory]
        [InlineData(HttpStatusCode.InternalServerError, "upstream error")]
        [InlineData(HttpStatusCode.OK, "<html>not json</html>")]
        [Trait("Rule", "SH156")]
        public async Task FindAsync_ViaCepErrorOrBadJson_IsUnavailable(HttpStatusCode status, string body)
        {
            // Arrange
            var sut = CreateSut(new StubHandler(_ => Json(status, body)));

            // Act
            var result = await sut.FindAsync("BR", "80010-000");

            // Assert
            result.Status.ShouldBe(PostalCodeLookupStatus.Unavailable, "a server error or an unreadable answer from ViaCEP is Unavailable, never a crash");
        }

        [Fact]
        [Trait("Rule", "SH157")]
        public async Task FindAsync_ViaCepFails_LogsNoResponseBody()
        {
            // Arrange
            const string secret = "Rua-Confidencial-do-Cliente-Maria";
            var logger = new CapturingLogger();
            var sut = CreateSut(new StubHandler(_ => Json(HttpStatusCode.OK, "{ \"logradouro\": \"" + secret + "\"  broken")), logger);
            var failing = CreateSut(new StubHandler(_ => Json(HttpStatusCode.InternalServerError, secret)), logger);

            // Act
            await sut.FindAsync("BR", "80010-000");
            await failing.FindAsync("BR", "80010-000");

            // Assert
            logger.Messages.ShouldNotBeEmpty("a failed lookup is logged");
            logger.Messages.ShouldAllBe(m => !m.Contains(secret), "the log never holds what ViaCEP answered");
        }

        [Fact]
        [Trait("Rule", "SH158")]
        public async Task FindAsync_CountryOtherThanBrazil_IsNotSupportedAndNothingIsSent()
        {
            // Arrange
            var handler = new StubHandler(_ => Json(HttpStatusCode.OK, RuaXvJson));
            var sut = CreateSut(handler);

            // Act
            var result = await sut.FindAsync("CA", "M5V 2T6");

            // Assert
            result.Status.ShouldBe(PostalCodeLookupStatus.NotSupported, "only Brazilian postal codes are looked up");
            handler.Paths.ShouldBeEmpty("another country never reaches ViaCEP");
        }
    }
}
