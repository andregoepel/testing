using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace AndreGoepel.Testing.E2E.Tests;

public class VirtualAuthenticatorTests
{
    private readonly IBrowserContext _context = Substitute.For<IBrowserContext>();
    private readonly IPage _page = Substitute.For<IPage>();
    private readonly ICDPSession _session = Substitute.For<ICDPSession>();

    public VirtualAuthenticatorTests() => _context.NewCDPSessionAsync(_page).Returns(_session);

    [Fact]
    public async Task EnableAsync_AddsAutoVerifyingPlatformAuthenticator()
    {
        // Act
        await VirtualAuthenticator.EnableAsync(_context, _page);

        // Assert
        await _session.Received(1).SendAsync("WebAuthn.enable");
        await _session
            .Received(1)
            .SendAsync(
                "WebAuthn.addVirtualAuthenticator",
                Arg.Is<Dictionary<string, object>>(args =>
                    ((Dictionary<string, object>)args["options"])["protocol"].Equals("ctap2")
                    && ((Dictionary<string, object>)args["options"])["isUserVerified"].Equals(true)
                )
            );
    }

    [Fact]
    public async Task DisableAsync_SessionAlive_DisablesWebAuthn()
    {
        // Arrange
        var authenticator = await VirtualAuthenticator.EnableAsync(_context, _page);

        // Act
        await authenticator.DisableAsync();

        // Assert
        await _session.Received(1).SendAsync("WebAuthn.disable");
    }

    [Fact]
    public async Task DisableAsync_SessionAlreadyClosed_SwallowsError()
    {
        // Arrange
        var authenticator = await VirtualAuthenticator.EnableAsync(_context, _page);
        _session
            .SendAsync("WebAuthn.disable")
            .ThrowsAsync(new PlaywrightException("Target closed"));

        // Act
        var ex = await Record.ExceptionAsync(authenticator.DisableAsync);

        // Assert
        Assert.Null(ex);
    }
}
