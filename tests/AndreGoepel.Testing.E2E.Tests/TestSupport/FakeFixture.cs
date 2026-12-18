using NSubstitute;

namespace AndreGoepel.Testing.E2E.Tests.TestSupport;

/// <summary>
/// An <see cref="E2EAppFixture"/> wired to substitute Playwright objects instead of a started Aspire
/// app, so fixture and base-class flows can be exercised without Docker or a browser.
/// </summary>
internal sealed class FakeFixture : E2EAppFixture
{
    public const string BaseUrl = "https://app.test/";

    public FakeFixture(IEmailLinkSource? mail = null)
        : base(
            new E2EAppFixtureOptions
            {
                CreateAppHostBuilder = _ =>
                    throw new InvalidOperationException("No app host in unit tests."),
                WebResourceName = "web",
                ProvisionAdminButtonText = "Create administrator",
            }
        )
    {
        BrowserStub.NewContextAsync(Arg.Any<BrowserNewContextOptions>()).Returns(ContextStub);
        ContextStub.NewPageAsync().Returns(PageStub);
        AttachBrowser(BrowserStub, BaseUrl, mail);
    }

    public IBrowser BrowserStub { get; } = Substitute.For<IBrowser>();

    public IBrowserContext ContextStub { get; } = Substitute.For<IBrowserContext>();

    public IPage PageStub { get; } = Substitute.For<IPage>();
}
