using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace RateAlerts.Tests;

public class AlertEndpointTests(AlertsApiFactory factory) : IClassFixture<AlertsApiFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();

    public Task InitializeAsync() => factory.ClearAlertsAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // AC1

    [Fact]
    public async Task AC1_Post_ValidRequest_Returns201AndStoresActiveRow()
    {
        var before = DateTime.UtcNow;

        var response = await PostAsync(email: "borrower@example.com", product: "30yr_fixed", rate: 6.125m);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal(7, id.Version);
        Assert.Equal("active", body.GetProperty("status").GetString());
        Assert.Equal($"/alerts/{id}", response.Headers.Location?.OriginalString);

        var row = await factory.WithDbAsync(db => db.Alerts.SingleAsync());
        Assert.Equal(id, row.Id);
        Assert.Equal("borrower@example.com", row.BorrowerEmail);
        Assert.Equal("30yr_fixed", row.LoanProduct);
        Assert.Equal(6.125m, row.TargetRate);
        Assert.Equal("active", row.Status);
        Assert.InRange(row.CreatedAt, before.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task Post_EmailIsTrimmedAndLowercased()
    {
        var body = await ReadJsonAsync(await PostAsync(email: "  Borrower@Example.COM "));

        Assert.Equal("borrower@example.com", body.GetProperty("borrowerEmail").GetString());
    }

    [Fact]
    public async Task Post_UnknownFields_AreIgnored()
    {
        var response = await PostRawAsync(
            """{"borrowerEmail":"a@example.com","loanProduct":"15yr_fixed","targetRate":6.5,"extra":{"x":1}}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // AC2

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("missing-domain@")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task AC2_Post_InvalidEmail_Returns400NamingBorrowerEmail(string? email)
    {
        await AssertFieldErrorsAsync(await PostAsync(email: email), "borrowerEmail");
    }

    [Theory]
    // Display names and brackets
    [InlineData("Bob <a@b.com>")]
    [InlineData("<a@b.com>")]
    [InlineData("a@b.com(note)")]
    // More than one address
    [InlineData("a@b.com, c@d.com")]
    [InlineData("a@b.com,c@d.com")]
    [InlineData("a@b.com; c@d.com")]
    [InlineData("a@b.com;c@d.com")]
    [InlineData("a@b.com c@d.com")]
    // Spaces and quoted local parts
    [InlineData("a b@c.com")]
    [InlineData("a\u00a0b@c.com")]
    [InlineData("\"a b\"@c.com")]
    // No dot that separates two parts of the domain
    [InlineData("x@y")]
    [InlineData("a@.com")]
    [InlineData("a@com.")]
    [InlineData("a@b.com.")]
    [InlineData("a@b..com")]
    [InlineData("a@[1.2.3.4]")]
    public async Task AC2_Post_NotOnePlainAddressWithDottedDomain_Returns400NamingBorrowerEmail(string email)
    {
        await AssertFieldErrorsAsync(await PostAsync(email: email), "borrowerEmail");
    }

    [Theory]
    [InlineData("borrower@example.com")]
    [InlineData("first.last+rates@example.com")]
    [InlineData("borrower@mail.example.co.uk")]
    [InlineData("o'neil_1@my-bank.example")]
    public async Task Post_OrdinaryEmail_IsAcceptedUnchanged(string email)
    {
        var response = await PostAsync(email: email);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(email, body.GetProperty("borrowerEmail").GetString());
    }

    [Theory]
    [InlineData(254, HttpStatusCode.Created)]
    [InlineData(255, HttpStatusCode.BadRequest)]
    public async Task Post_EmailLength_IsLimitedTo254(int length, HttpStatusCode expected)
    {
        const string domain = "@example.com";
        var email = new string('a', length - domain.Length) + domain;

        // Surrounding whitespace is trimmed first, so it does not count towards the limit.
        var response = await PostAsync(email: $" {email} ");

        Assert.Equal(expected, response.StatusCode);
    }

    // AC3

    [Theory]
    [InlineData("0")]
    [InlineData("0.000")]
    [InlineData("-0.001")]
    [InlineData("-6.5")]
    [InlineData("15.001")]
    [InlineData("100")]
    public async Task AC3_Post_RateOutOfRange_Returns400NamingTargetRate(string rate)
    {
        await AssertFieldErrorsAsync(await PostRawAsync(ValidJsonWithRate(rate)), "targetRate");
    }

    [Theory]
    [InlineData("""{"borrowerEmail":"a@example.com","loanProduct":"30yr_fixed"}""")]
    [InlineData("""{"borrowerEmail":"a@example.com","loanProduct":"30yr_fixed","targetRate":null}""")]
    public async Task AC3_Post_MissingRate_Returns400NamingTargetRate(string json)
    {
        await AssertFieldErrorsAsync(await PostRawAsync(json), "targetRate");
    }

    [Theory]
    [InlineData("6.1234")]
    [InlineData("6.1249")]
    [InlineData("0.0004")]
    [InlineData("14.9999")]
    public async Task Post_RateWithMoreThanThreeDecimals_IsRejectedNotRounded(string rate)
    {
        await AssertFieldErrorsAsync(await PostRawAsync(ValidJsonWithRate(rate)), "targetRate");
    }

    [Theory]
    [InlineData("0.001")]
    [InlineData("6.5000")]
    [InlineData("15")]
    [InlineData("15.000")]
    public async Task Post_RateOnBoundaryOrWithTrailingZeros_IsAccepted(string rate)
    {
        var response = await PostRawAsync(ValidJsonWithRate(rate));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // AC4

    [Theory]
    [InlineData("20yr_fixed")]
    [InlineData("30YR_FIXED")]
    [InlineData(" 30yr_fixed")]
    [InlineData("")]
    [InlineData(null)]
    public async Task AC4_Post_UnknownLoanProduct_Returns400NamingLoanProduct(string? product)
    {
        await AssertFieldErrorsAsync(await PostAsync(product: product), "loanProduct");
    }

    // AC5

    [Theory]
    [InlineData("6.5")]
    [InlineData("6.5000")]
    [InlineData("15")]
    public async Task AC5_Get_CreatedAlert_Returns200WithExactlyThePostedData(string rate)
    {
        var created = await PostRawAsync(ValidJsonWithRate(rate));
        var createdJson = await created.Content.ReadAsStringAsync();

        var fetched = await _client.GetAsync(created.Headers.Location);

        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        // Text comparison: a rate returned as 6.5 then 6.500, or a createdAt that loses
        // precision in Postgres, must fail here.
        Assert.Equal(createdJson, await fetched.Content.ReadAsStringAsync());

        var body = JsonDocument.Parse(createdJson).RootElement;
        Assert.Equal(
            ["id", "borrowerEmail", "loanProduct", "targetRate", "status", "createdAt"],
            body.EnumerateObject().Select(p => p.Name));
        Assert.Equal("a@example.com", body.GetProperty("borrowerEmail").GetString());
        Assert.Equal("30yr_fixed", body.GetProperty("loanProduct").GetString());
        Assert.Equal(decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture),
            body.GetProperty("targetRate").GetDecimal());
        Assert.Matches(@"^\d+\.\d{3}$", body.GetProperty("targetRate").GetRawText());
        Assert.EndsWith("Z", body.GetProperty("createdAt").GetString());
    }

    [Fact]
    public async Task AC5_Get_CreatedAtFinerThanPostgresStores_StillMatchesPost()
    {
        // Linux clocks tick every 100 ns but Postgres keeps microseconds; macOS clocks hide the difference.
        var clock = new FixedClock(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero).AddTicks(1234567));
        var client = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<TimeProvider>(clock))).CreateClient();

        var created = await PostRawAsync(ValidJsonWithRate("6.5"), client);
        var fetched = await client.GetAsync(created.Headers.Location);

        var createdJson = await created.Content.ReadAsStringAsync();
        Assert.Contains("\"createdAt\":\"2026-01-02T03:04:05.123456Z\"", createdJson);
        Assert.Equal(createdJson, await fetched.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AC5_Get_UnknownId_Returns404()
    {
        var response = await _client.GetAsync($"/alerts/{Guid.NewGuid()}");

        await AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_NonGuidId_Returns404()
    {
        var response = await _client.GetAsync("/alerts/not-a-guid");

        await AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    // Added criterion, Q18f

    [Fact]
    public async Task Q18f_Post_DuplicateActiveAlertInAnyEmailCase_Returns409AndNoNewRow()
    {
        var first = await ReadJsonAsync(await PostRawAsync(
            """{"borrowerEmail":"borrower@example.com","loanProduct":"30yr_fixed","targetRate":6.5}"""));

        var duplicate = await PostRawAsync(
            """{"borrowerEmail":" BORROWER@Example.com","loanProduct":"30yr_fixed","targetRate":6.500}""");

        var problem = await AssertProblemAsync(duplicate, HttpStatusCode.Conflict);
        Assert.Equal(first.GetProperty("id").GetGuid(), problem.GetProperty("existingAlertId").GetGuid());
        Assert.Equal(1, await factory.WithDbAsync(db => db.Alerts.CountAsync()));
    }

    [Fact]
    public async Task Q18_Post_SimultaneousDuplicates_CreateOneRowAndTheRestGet409()
    {
        const int requests = 20;

        var responses = await Task.WhenAll(Enumerable.Range(0, requests).Select(_ => PostAsync()));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(requests - 1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await factory.WithDbAsync(db => db.Alerts.CountAsync()));
    }

    [Fact]
    public async Task Q18_Post_DifferentRateOrProduct_IsASeparateAlert()
    {
        var responses = new[]
        {
            await PostAsync(product: "30yr_fixed", rate: 6.0m),
            await PostAsync(product: "30yr_fixed", rate: 5.5m),
            await PostAsync(product: "15yr_fixed", rate: 6.0m),
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
    }

    [Fact]
    public async Task Q18_Post_WhenMatchingAlertIsNotActive_Returns201()
    {
        await PostAsync();
        await factory.WithDbAsync(db => db.Alerts.ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, "inactive")));

        var response = await PostAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // Unreadable bodies. Checked in Production too, where the framework default is an empty 400.

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Post_AllFieldsMissing_Returns400NamingEveryField(string environment)
    {
        var response = await PostRawAsync("{}", ClientFor(environment));

        await AssertFieldErrorsAsync(response, "borrowerEmail", "loanProduct", "targetRate");
    }

    [Theory]
    [InlineData("Development", """{"borrowerEmail":"a@example.com","loanProduct":"30yr_fixed","targetRate":"6.5"}""", "targetRate")]
    [InlineData("Production", """{"borrowerEmail":"a@example.com","loanProduct":"30yr_fixed","targetRate":"6.5"}""", "targetRate")]
    [InlineData("Production", """{"borrowerEmail":"a@example.com","loanProduct":"30yr_fixed","targetRate":true}""", "targetRate")]
    [InlineData("Production", """{"borrowerEmail":"a@example.com","loanProduct":"30yr_fixed","targetRate":1e400}""", "targetRate")]
    [InlineData("Production", """{"borrowerEmail":42,"loanProduct":"30yr_fixed","targetRate":6.5}""", "borrowerEmail")]
    [InlineData("Production", """{"borrowerEmail":"a@example.com","loanProduct":["30yr_fixed"],"targetRate":6.5}""", "loanProduct")]
    [InlineData("Production", """{"BORROWEREMAIL":42,"loanProduct":"30yr_fixed","targetRate":6.5}""", "borrowerEmail")]
    public async Task Post_WrongJsonType_Returns400NamingTheField(string environment, string json, string field)
    {
        await AssertFieldErrorsAsync(await PostRawAsync(json, ClientFor(environment)), field);
    }

    [Theory]
    [InlineData("Development", "{not json")]
    [InlineData("Production", "{not json")]
    [InlineData("Production", "")]
    [InlineData("Production", "null")]
    [InlineData("Production", "[]")]
    [InlineData("Production", "\"text\"")]
    public async Task Post_MalformedOrEmptyBody_Returns400ProblemDetails(string environment, string json)
    {
        await AssertProblemAsync(await PostRawAsync(json, ClientFor(environment)), HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Post_NonJsonContentType_Returns415(string environment)
    {
        var response = await ClientFor(environment).PostAsync("/alerts", new StringContent("hello"));

        await AssertProblemAsync(response, HttpStatusCode.UnsupportedMediaType);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private HttpClient ClientFor(string environment) =>
        factory.WithWebHostBuilder(builder => builder.UseEnvironment(environment)).CreateClient();

    private static string ValidJsonWithRate(string rate) =>
        $$"""{"borrowerEmail":"a@example.com","loanProduct":"30yr_fixed","targetRate":{{rate}}}""";

    private Task<HttpResponseMessage> PostAsync(
        string? email = "a@example.com", string? product = "30yr_fixed", decimal? rate = 6.5m) =>
        _client.PostAsJsonAsync("/alerts", new { borrowerEmail = email, loanProduct = product, targetRate = rate });

    private Task<HttpResponseMessage> PostRawAsync(string json, HttpClient? client = null) =>
        (client ?? _client).PostAsync("/alerts", new StringContent(json, Encoding.UTF8, "application/json"));

    private static Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await ReadJsonAsync(response);
        Assert.Equal((int)expected, problem.GetProperty("status").GetInt32());
        return problem;
    }

    private async Task AssertFieldErrorsAsync(HttpResponseMessage response, params string[] fields)
    {
        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(fields, problem.GetProperty("errors").EnumerateObject().Select(e => e.Name));
        Assert.Equal(0, await factory.WithDbAsync(db => db.Alerts.CountAsync()));
    }
}
