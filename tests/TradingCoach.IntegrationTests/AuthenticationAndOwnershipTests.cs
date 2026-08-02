using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using TradingCoach.Contracts.Authentication;
using TradingCoach.Contracts.Enums;
using TradingCoach.Contracts.Importing;
using TradingCoach.Contracts.Trades;
using TradingCoach.Contracts.TradingAccounts;

namespace TradingCoach.IntegrationTests;

[Collection(PostgreSqlTestGroup.Name)]
public sealed class AuthenticationAndOwnershipTests(PostgreSqlFixture fixture)
{
    private const string Password = "LocalTest!42Secure";

    [Fact]
    public async Task RegistrationAndLoginSucceedWithValidCredentials()
    {
        using var client = fixture.CreateApiClient();
        var email = UniqueEmail();

        var registration = await client.PostAsJsonAsync(
            "/api/auth/register",
            new IdentityRegisterRequest(email, Password));
        var login = await client.PostAsJsonAsync(
            "/api/auth/login?useCookies=false&useSessionCookies=false",
            new IdentityLoginRequest(email, Password));

        registration.StatusCode.Should().Be(HttpStatusCode.OK);
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var tokens = await login.Content.ReadFromJsonAsync<IdentityAccessTokenResponse>();
        tokens!.AccessToken.Should().NotBeNullOrWhiteSpace();
        tokens.RefreshToken.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task DuplicateRegistrationIsHandledWithoutInternalIdentityData()
    {
        using var client = fixture.CreateApiClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email);

        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new IdentityRegisterRequest(email, Password));
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        body.Should().NotContainEquivalentOf("password_hash");
        body.Should().NotContainEquivalentOf("security_stamp");
    }

    [Fact]
    public async Task LoginFailureDoesNotDiscloseWhetherEmailExists()
    {
        using var client = fixture.CreateApiClient();
        var existingEmail = UniqueEmail();
        await RegisterAsync(client, existingEmail);

        var existingFailure = await client.PostAsJsonAsync(
            "/api/auth/login?useCookies=false&useSessionCookies=false",
            new IdentityLoginRequest(existingEmail, "WrongPassword!42"));
        var missingFailure = await client.PostAsJsonAsync(
            "/api/auth/login?useCookies=false&useSessionCookies=false",
            new IdentityLoginRequest(UniqueEmail(), "WrongPassword!42"));

        existingFailure.StatusCode.Should().Be(missingFailure.StatusCode);
        var existingBody = await existingFailure.Content.ReadAsStringAsync();
        var missingBody = await missingFailure.Content.ReadAsStringAsync();
        using var existingProblem = JsonDocument.Parse(existingBody);
        using var missingProblem = JsonDocument.Parse(missingBody);
        existingProblem.RootElement.GetProperty("title").GetString().Should()
            .Be(missingProblem.RootElement.GetProperty("title").GetString());
        existingBody.Should().NotContainEquivalentOf(existingEmail);
    }

    [Fact]
    public async Task UnauthenticatedAccountListReturnsUnauthorized()
    {
        using var client = fixture.CreateApiClient();

        var response = await client.GetAsync("/api/trading-accounts");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CurrentUserReturnsOnlyIdAndEmail()
    {
        using var client = fixture.CreateApiClient();
        var email = UniqueEmail();
        await AuthenticateAsync(client, email);

        var response = await client.GetAsync("/api/auth/me");
        var body = await response.Content.ReadAsStringAsync();
        var currentUser = await response.Content.ReadFromJsonAsync<CurrentUserResponse>();

        currentUser!.Email.Should().Be(email);
        currentUser.Id.Should().NotBeEmpty();
        body.Should().NotContainEquivalentOf("password");
        body.Should().NotContainEquivalentOf("stamp");
    }

    [Fact]
    public async Task UserOnlyListsOwnedAccounts()
    {
        using var userA = fixture.CreateApiClient();
        using var userB = fixture.CreateApiClient();
        await AuthenticateAsync(userA, UniqueEmail());
        await AuthenticateAsync(userB, UniqueEmail());
        var accountA = await CreateAccountAsync(userA, "User A account");
        var accountB = await CreateAccountAsync(userB, "User B account");

        var userAAccounts = await userA.GetFromJsonAsync<IReadOnlyList<TradingAccountResponse>>(
            "/api/trading-accounts");

        userAAccounts.Should().Contain(account => account.Id == accountA.Id);
        userAAccounts.Should().NotContain(account => account.Id == accountB.Id);
    }

    [Fact]
    public async Task UserCannotRetrieveAnotherUsersAccount()
    {
        var context = await CreateTwoUserContextAsync();
        using var userA = context.UserA;
        using var userB = context.UserB;

        var response = await userB.GetAsync($"/api/trading-accounts/{context.AccountA.Id:D}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UserCannotCreateTradeInAnotherUsersAccount()
    {
        var context = await CreateTwoUserContextAsync();
        using var userA = context.UserA;
        using var userB = context.UserB;

        var response = await userB.PostAsJsonAsync("/api/trades", CreateTradeRequest(context.AccountA.Id));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UserCannotUploadImportToAnotherUsersAccount()
    {
        var context = await CreateTwoUserContextAsync();
        using var userA = context.UserA;
        using var userB = context.UserB;

        using var content = CsvContent(StandardCsv("ownership-exec"), "ownership.csv");
        var response = await userB.PostAsync(
            $"/api/trading-accounts/{context.AccountA.Id:D}/imports/tradovate",
            content);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UserCannotAccessAnotherUsersTradeOrImportBatch()
    {
        var context = await CreateTwoUserContextAsync();
        using var userA = context.UserA;
        using var userB = context.UserB;
        var tradeResponse = await userA.PostAsJsonAsync("/api/trades", CreateTradeRequest(context.AccountA.Id));
        var trade = await tradeResponse.Content.ReadFromJsonAsync<TradeResponse>();
        using var csv = CsvContent(StandardCsv($"private-{Guid.NewGuid():N}"), "private.csv");
        var importResponse = await userA.PostAsync(
            $"/api/trading-accounts/{context.AccountA.Id:D}/imports/tradovate",
            csv);
        var import = await importResponse.Content.ReadFromJsonAsync<TradeImportResponse>();

        var hiddenTrade = await userB.GetAsync($"/api/trades/{trade!.Id:D}");
        var hiddenBatch = await userB.GetAsync(
            $"/api/trading-accounts/{context.AccountA.Id:D}/imports/{import!.ImportBatchId:D}");

        hiddenTrade.StatusCode.Should().Be(HttpStatusCode.NotFound);
        hiddenBatch.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<TwoUserContext> CreateTwoUserContextAsync()
    {
        var userA = fixture.CreateApiClient();
        var userB = fixture.CreateApiClient();
        await AuthenticateAsync(userA, UniqueEmail());
        await AuthenticateAsync(userB, UniqueEmail());
        var accountA = await CreateAccountAsync(userA, $"Owned {Guid.NewGuid():N}");
        return new(userA, userB, accountA);
    }

    internal static async Task AuthenticateAsync(HttpClient client, string email)
    {
        await RegisterAsync(client, email);
        var login = await client.PostAsJsonAsync(
            "/api/auth/login?useCookies=false&useSessionCookies=false",
            new IdentityLoginRequest(email, Password));
        login.EnsureSuccessStatusCode();
        var tokens = await login.Content.ReadFromJsonAsync<IdentityAccessTokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
    }

    internal static async Task<TradingAccountResponse> CreateAccountAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/trading-accounts", new CreateTradingAccountRequest
        {
            Name = name,
            Broker = "Tradovate",
            AccountType = AccountType.Demo,
            StartingBalance = 50_000m,
            Currency = "USD",
            IsActive = true,
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TradingAccountResponse>())!;
    }

    internal static MultipartFormDataContent CsvContent(string csv, string fileName)
    {
        var content = new MultipartFormDataContent();
        content.Add(new StringContent(csv, Encoding.UTF8, "text/csv"), "file", fileName);
        content.Add(new StringContent("America/New_York"), "sourceTimeZoneId");
        return content;
    }

    internal static string StandardCsv(string executionId) =>
        $"Symbol,Side,Qty,Price,Timestamp,Execution ID,Commission,Fees\nNQ,Buy,1,20000,2026-07-31T13:30:00Z,{executionId},1,0.25";

    internal static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.test";

    private static async Task RegisterAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new IdentityRegisterRequest(email, Password));
        response.EnsureSuccessStatusCode();
    }

    private static CreateTradeRequest CreateTradeRequest(Guid accountId) => new()
    {
        TradingAccountId = accountId,
        Instrument = "NQ",
        ContractSymbol = "NQU6",
        Direction = TradeDirection.Long,
        OpenedAt = DateTimeOffset.UtcNow,
        Session = TradingSession.NewYorkAm,
        HigherTimeframeBias = MarketBias.Bullish,
        FollowedTradingPlan = true,
    };

    private sealed record TwoUserContext(
        HttpClient UserA,
        HttpClient UserB,
        TradingAccountResponse AccountA);
}
