using AndreGoepel.Testing.E2E.Tests.TestSupport;
using NSubstitute;

namespace AndreGoepel.Testing.E2E.Tests;

public class E2ETestBaseTests
{
    private const string LoginUrl = "https://app.test/Account/Login";
    private const string HomeUrl = "https://app.test/";

    #region Helpers

    private sealed class AccountFlows(FakeFixture fixture) : E2ETestBase<FakeFixture>(fixture)
    {
        public IPage CurrentPage => Page;

        public Task Login(string email, string password) => LoginAsync(email, password);

        public Task LoginAsAdmin() => LoginAsAdminAsync();

        public Task<string> Register(string? email = null) => RegisterAsync(email);

        public Task ConfirmEmail(string email) => ConfirmEmailAsync(email);

        public Task Logout() => LogoutAsync();
    }

    private static async Task<(AccountFlows Flows, FakeFixture Fixture)> StartAsync(
        IEmailLinkSource? mail = null
    )
    {
        var fixture = new FakeFixture(mail);
        var flows = new AccountFlows(fixture);
        await flows.InitializeAsync();
        return (flows, fixture);
    }

    private static ILocator SubmitButton(IPage page)
    {
        var submit = Substitute.For<ILocator>();
        page.Locator(PageExtensions.SubmitControlSelector).First.Returns(submit);
        return submit;
    }

    private static void LeavesLoginAfter(IPage page, params Task[] results) =>
        page.WaitForURLAsync(Arg.Any<Func<string, bool>>(), Arg.Any<PageWaitForURLOptions>())
            .Returns(results[0], results[1..]);

    #endregion

    [Fact]
    public async Task InitializeAsync_OpensTracedPageInFreshContext()
    {
        // Act
        var (flows, fixture) = await StartAsync();

        // Assert
        Assert.Same(fixture.PageStub, flows.CurrentPage);
        await fixture
            .ContextStub.Tracing.Received(1)
            .StartAsync(Arg.Is<TracingStartOptions>(o => o.Screenshots == true));
    }

    [Fact]
    public async Task DisposeAsync_PassingTest_DiscardsTraceAndClosesContext()
    {
        // Arrange
        var (flows, fixture) = await StartAsync();

        // Act
        await flows.DisposeAsync();

        // Assert
        await fixture.ContextStub.Tracing.Received(1).StopAsync();
        await fixture.ContextStub.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task LoginAsync_FillsCredentialsAndSubmits()
    {
        // Arrange
        var (flows, fixture) = await StartAsync();
        var submit = SubmitButton(fixture.PageStub);
        LeavesLoginAfter(fixture.PageStub, Task.CompletedTask);

        // Act
        await flows.Login("bob@e2e.test", "secret");

        // Assert
        await fixture.PageStub.Received(1).GotoAsync("/Account/Login");
        await fixture.PageStub.Received(1).FillAsync("[name='Email']", "bob@e2e.test");
        await fixture.PageStub.Received(1).FillAsync("[name='Password']", "secret");
        await submit.Received(1).ClickAsync();
    }

    [Fact]
    public async Task LoginAsync_SubmitLost_ClicksAgain()
    {
        // Arrange
        var (flows, fixture) = await StartAsync();
        var submit = SubmitButton(fixture.PageStub);
        LeavesLoginAfter(
            fixture.PageStub,
            Task.FromException(new TimeoutException()),
            Task.CompletedTask
        );

        // Act
        await flows.Login("bob@e2e.test", "secret");

        // Assert
        await submit.Received(2).ClickAsync();
    }

    [Fact]
    public async Task LoginAsAdminAsync_ProvisionsThenLogsInAsAdministrator()
    {
        // Arrange
        var (flows, fixture) = await StartAsync();
        fixture.PageStub.Url.Returns(HomeUrl);
        SubmitButton(fixture.PageStub);
        LeavesLoginAfter(fixture.PageStub, Task.CompletedTask);

        // Act
        await flows.LoginAsAdmin();

        // Assert
        await fixture.PageStub.Received(1).GotoAsync("/Setup");
        await fixture.PageStub.Received(1).FillAsync("[name='Email']", TestData.AdminEmail);
    }

    [Fact]
    public async Task RegisterAsync_NoEmailGiven_RegistersGeneratedAddress()
    {
        // Arrange
        var (flows, fixture) = await StartAsync();
        var submit = SubmitButton(fixture.PageStub);

        // Act
        var email = await flows.Register();

        // Assert
        Assert.EndsWith("@e2e.test", email);
        await fixture.PageStub.Received(1).FillAsync("[name='Email']", email);
        await fixture
            .PageStub.Received(1)
            .FillAsync("[name='NewPassword']", TestData.DefaultPassword);
        await submit.Received(1).ClickAsync();
    }

    [Fact]
    public async Task ConfirmEmailAsync_NoMailSource_Throws()
    {
        // Arrange
        var (flows, _) = await StartAsync();

        // Act / Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            flows.ConfirmEmail("bob@e2e.test")
        );
    }

    [Fact]
    public async Task ConfirmEmailAsync_LinkDelivered_OpensIt()
    {
        // Arrange
        var mail = Substitute.For<IEmailLinkSource>();
        const string link = "https://app.test/Account/ConfirmEmail?userId=1";
        mail.WaitForLinkAsync(
                "bob@e2e.test",
                "Account/ConfirmEmail",
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(link);
        var (flows, fixture) = await StartAsync(mail);

        // Act
        await flows.ConfirmEmail("bob@e2e.test");

        // Assert
        await fixture.PageStub.Received(1).GotoAsync(link);
    }

    [Fact]
    public async Task LogoutAsync_OpensSignOutEndpoint()
    {
        // Arrange
        var (flows, fixture) = await StartAsync();

        // Act
        await flows.Logout();

        // Assert
        await fixture.PageStub.Received(1).GotoAsync("/Account/SignOutAndRedirect");
    }
}
