using System;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Services;

namespace Emby.Oppo
{
    /// <summary>
    /// Administrator check for the web remote's service (its other routes stay open to any signed-in user):
    /// restarting the OPPO over SSH and saving the plugin's settings are for Emby administrators only.
    /// </summary>
    internal static class AdminAccess
    {
        /// <summary>Taken by every write of the plugin's settings (settings page save and the remote's own saves).</summary>
        internal static readonly object ConfigLock = new object();

        /// <summary>True for an administrator (or a server API key, which Emby treats as administrator).</summary>
        internal static bool IsAdmin(IAuthorizationContext auth, IUserManager users, IRequest request)
        {
            try
            {
                var info = auth.GetAuthorizationInfo(request);
                if (info == null) return false;
                string id = info.UserId.ToString();
                if (string.IsNullOrEmpty(id) || id == Guid.Empty.ToString() || id == Guid.Empty.ToString("N") || id == "0")
                    return !string.IsNullOrEmpty(info.Token);   // API key: no user behind it
                User user = null;
                if (Guid.TryParse(id, out var guid))
                    user = typeof(IUserManager).GetMethod("GetUserById", new[] { typeof(Guid) })?.Invoke(users, new object[] { guid }) as User;
                else if (long.TryParse(id, out var internalId))
                    user = typeof(IUserManager).GetMethod("GetUserById", new[] { typeof(long) })?.Invoke(users, new object[] { internalId }) as User;
                return user != null && user.Policy != null && user.Policy.IsAdministrator;
            }
            catch (Exception)
            {
                return false;   // when in doubt, refuse
            }
        }

        internal static string Refusal(bool fr) => L10n.T(fr,
            "Only an Emby administrator can do this.",
            "Seul un administrateur Emby peut faire cela.");
    }
}
