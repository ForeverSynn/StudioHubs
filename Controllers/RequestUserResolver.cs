using System;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Net;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.StudioHubs.Controllers;

/// <summary>
/// Works out which Jellyfin user made a request from the request's access token.
/// The X-Emby-UserId header alone is never trusted: anyone can send any user id in it.
/// </summary>
internal static class RequestUserResolver
{
    public static async Task<(User? User, Guid UserId)> ResolveAsync(
        IAuthorizationContext authContext,
        IUserManager users,
        HttpRequest request)
    {
        AuthorizationInfo info;
        try
        {
            info = await authContext.GetAuthorizationInfo(request).ConfigureAwait(false);
        }
        catch
        {
            return (null, Guid.Empty);
        }

        var userId = PickUserId(
            info?.IsAuthenticated == true,
            info?.UserId ?? Guid.Empty,
            info?.IsApiKey == true,
            request.Headers["X-Emby-UserId"].FirstOrDefault() ??
            request.Headers["X-MediaBrowser-UserId"].FirstOrDefault());

        if (userId == Guid.Empty)
        {
            return (null, Guid.Empty);
        }

        var user = users.GetUserById(userId);
        return user is null ? (null, Guid.Empty) : (user, userId);
    }

    /// <summary>
    /// A valid user token names its own user. An API key (server admin access, no user of its own)
    /// may name the user it acts for in the X-Emby-UserId header. Anything else is no user.
    /// </summary>
    internal static Guid PickUserId(bool isAuthenticated, Guid tokenUserId, bool isApiKey, string? headerUserId)
    {
        if (!isAuthenticated)
        {
            return Guid.Empty;
        }

        if (tokenUserId != Guid.Empty)
        {
            return tokenUserId;
        }

        if (isApiKey && Guid.TryParse(headerUserId, out var headerId) && headerId != Guid.Empty)
        {
            return headerId;
        }

        return Guid.Empty;
    }
}
