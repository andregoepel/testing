using AndreGoepel.Testing.E2E.Tests.TestSupport;
using NSubstitute;

namespace AndreGoepel.Testing.E2E.Tests;

public class E2EAppFixtureTests
{
    private const string SetupUrl = "https://app.test/Setup";
    private const string HomeUrl = "https://app.test/";

    #region Helpers

    private static void WaitForUrlResults(IPage page, params Task[] results) =>
        page.WaitForURLAsync(Arg.Any<Func<string, bool>>(), Arg.Any<PageWaitForURLOptions>())
            .Returns(results[0], results[1..]);

    #endregion

    [Fact]
    public void Browser_NotStarted_Throws()
    {
        // Arrange
        var fixture = new E2EAppFixture(
            new E2EAppFixtureOptions
            {
                CreateAppHostBuilder = _ => throw new InvalidOperationException(),
                WebResourceName = "web",
                ProvisionAdminButtonText = "Create",
            }
        );

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => fixture.Browser);
    }

    [Fact]
    public async Task NewContextAsync_UsesAppBaseUrlAndAcceptsDevCertificate()
    {
        // Arrange
        var fixture = new FakeFixture();

        // Act
        var context = await fixture.NewContextAsync();

        // Assert
        Assert.Same(fixture.ContextStub, context);
        await fixture
            .BrowserStub.Received(1)
            .NewContextAsync(
                Arg.Is<BrowserNewContextOptions>(o =>
                    o.BaseURL == FakeFixture.BaseUrl && o.IgnoreHTTPSErrors == true
                )
            );
    }

    [Fact]
    public async Task ProvisionAdminAsync_SetupPage_SubmitsAdministratorOnce()
    {
        // Arrange
        var fixture = new FakeFixture();
        fixture.PageStub.Url.Returns(SetupUrl);
        WaitForUrlResults(fixture.PageStub, Task.CompletedTask);

        // Act
        await fixture.ProvisionAdminAsync();
        await fixture.ProvisionAdminAsync();

        // Assert
        await fixture.PageStub.Received(1).GotoAsync("/Setup");
        await fixture.PageStub.Received(1).FillAsync("[name='Email']", TestData.AdminEmail);
        await fixture
            .PageStub.Received(1)
            .FillAsync("[name='ConfirmPassword']", TestData.DefaultPassword);
        fixture
            .PageStub.Received(1)
            .GetByRole(
                AriaRole.Button,
                Arg.Is<PageGetByRoleOptions>(o => o.Name == "Create administrator")
            );
    }

    [Fact]
    public async Task ProvisionAdminAsync_AlreadySetUp_SkipsForm()
    {
        // Arrange
        var fixture = new FakeFixture();
        fixture.PageStub.Url.Returns(HomeUrl);

        // Act
        await fixture.ProvisionAdminAsync();

        // Assert
        await fixture.PageStub.DidNotReceive().FillAsync(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ProvisionAdminAsync_SubmitLostButSetupFinished_StopsRetrying()
    {
        // Arrange
        var fixture = new FakeFixture();
        fixture.PageStub.Url.Returns(SetupUrl, HomeUrl);
        WaitForUrlResults(fixture.PageStub, Task.FromException(new TimeoutException()));

        // Act
        await fixture.ProvisionAdminAsync();

        // Assert
        await fixture.PageStub.Received(1).ReloadAsync();
        await fixture.PageStub.Received(1).FillAsync("[name='Email']", TestData.AdminEmail);
    }

    [Fact]
    public async Task ProvisionAdminAsync_SubmitLostAndStillOnSetup_SubmitsAgain()
    {
        // Arrange
        var fixture = new FakeFixture();
        fixture.PageStub.Url.Returns(SetupUrl);
        WaitForUrlResults(
            fixture.PageStub,
            Task.FromException(new TimeoutException()),
            Task.CompletedTask
        );

        // Act
        await fixture.ProvisionAdminAsync();

        // Assert
        await fixture.PageStub.Received(2).FillAsync("[name='Email']", TestData.AdminEmail);
    }

    [Fact]
    public async Task DisposeAsync_DisposesBrowserAndMailSource()
    {
        // Arrange
        var mail = Substitute.For<IEmailLinkSource, IDisposable>();
        var fixture = new FakeFixture(mail);

        // Act
        await fixture.DisposeAsync();

        // Assert
        await fixture.BrowserStub.Received(1).DisposeAsync();
        ((IDisposable)mail).Received(1).Dispose();
    }
}
