using System.Net;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Services.App;
using AegisVault.Tests.Fakes;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-1.3 logout / FSR-4.2 session management. NFSR-3.1: 15-min idle deadline on the session row.
// SFR-1.8 / FSR-4.3: logout revokes the session. Password-only "pending" tokens are separated from
// full-session tokens so a pending token can't be used on protected routes.
public class UserSessionControlTests
{
    private readonly FakeSessionMapper _sessions = new();

    private UserSessionControl CreateControl()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = "unit-test-signing-key-that-is-quite-long-1234567890",
                ["Jwt:Issuer"] = "AegisVault",
                ["Jwt:Audience"] = "AegisVault",
            })
            .Build();
        return new UserSessionControl(_sessions, config);
    }

    [Fact]
    public async Task CreateUserSessionAsync_IssuesJwtAndPersistsSessionWithIdleDeadline()
    {
        var userId = Guid.NewGuid();

        var jwt = await CreateControl().CreateUserSessionAsync(userId, UserRole.USER, ClientType.WEB, IPAddress.Loopback, "agent");

        Assert.False(string.IsNullOrWhiteSpace(jwt));
        var session = Assert.Single(_sessions.SessionsFor(userId));
        Assert.False(string.IsNullOrEmpty(session.JwtId));
        Assert.NotEqual(jwt, session.TokenHash); // raw token is never stored
        Assert.InRange((session.ExpiresAt - session.IssuedAt).TotalMinutes, 14.5, 15.5);
    }

    [Fact]
    public async Task CreateUserSessionAsync_FullSessionTokenIsNotAcceptedAsPendingToken()
    {
        var control = CreateControl();

        var fullToken = await control.CreateUserSessionAsync(Guid.NewGuid(), UserRole.USER, ClientType.WEB, null, null);

        // A full session token has no stage=pending claim, so the pending-token path must reject it.
        Assert.Null(control.ValidatePendingToken(fullToken));
    }

    [Fact]
    public async Task CreatePendingAuthAsync_IssuesPendingTokenValidatableToUserAndJti()
    {
        var userId = Guid.NewGuid();
        var control = CreateControl();

        var pendingToken = await control.CreatePendingAuthAsync(userId, ClientType.WEB, null, null);
        var validated = control.ValidatePendingToken(pendingToken);

        Assert.NotNull(validated);
        Assert.Equal(userId, validated!.Value.userId);
        Assert.Equal(_sessions.SessionsFor(userId).Single().JwtId, validated.Value.jti);
    }

    [Fact]
    public void ValidatePendingToken_GarbageToken_ReturnsNull()
    {
        Assert.Null(CreateControl().ValidatePendingToken("not-a-jwt"));
    }

    [Fact]
    public async Task RevokeSessionByJwtIdAsync_ExistingSession_RevokesAndReturnsTrue()
    {
        var userId = Guid.NewGuid();
        var control = CreateControl();
        await control.CreateUserSessionAsync(userId, UserRole.USER, ClientType.WEB, null, null);
        var jwtId = _sessions.SessionsFor(userId).Single().JwtId;

        var revoked = await control.RevokeSessionByJwtIdAsync(jwtId!);

        Assert.True(revoked);
        Assert.NotNull(_sessions.SessionsFor(userId).Single().RevokedAt);
    }

    [Fact]
    public async Task RevokeSessionByJwtIdAsync_UnknownJwtId_ReturnsFalse()
    {
        Assert.False(await CreateControl().RevokeSessionByJwtIdAsync(Guid.NewGuid().ToString()));
    }
}
