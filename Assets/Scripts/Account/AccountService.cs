using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using UnityEngine;

/// <summary>One player's account as it is kept in Cloud Save. <see cref="playerId"/> is the Unity Authentication
/// PlayerId: issued by Unity when the account is created and never changes. <see cref="uid"/> is the 11-digit
/// number players see, derived from it by <see cref="AccountRules.UidFromPlayerId"/>.</summary>
[Serializable]
public class AccountRecord
{
    public string uid;           // 11 digits, e.g. 48213907561
    public string playerId;      // Unity Authentication PlayerId
    public string username;
    public string email;
    public string createdAt;     // ISO-8601 UTC
    public string lastLoginAt;   // ISO-8601 UTC
    public int loginCount;
}

/// <summary>One sign-in, from login to sign-out. A session with no <see cref="endedAt"/> was closed without
/// signing out (the game was quit, or crashed).</summary>
[Serializable]
public class LoginSession
{
    public string sessionId;
    public string uid;
    public string method;        // "register" | "password" | "resume"
    public string startedAt;
    public string endedAt;
    public string platform;
    public string device;
    public string gameVersion;
}

/// <summary>Validation and server failures, worded for the player.</summary>
public class AccountException : Exception
{
    public AccountException(string message, Exception inner = null) : base(message, inner) { }
}

/// <summary>
/// Account creation and login on Unity Gaming Services.
/// <list type="bullet">
/// <item>Unity Authentication holds the credentials: username + password (hashed by Unity, never stored by us),
/// and issues the PlayerId the 11-digit UID is derived from.</item>
/// <item>Cloud Save holds the account record (<see cref="AccountKey"/>) and the login history
/// (<see cref="SessionsKey"/>), both in the player's private Default bucket, so only that player can read them.</item>
/// </list>
/// Unity caches a session token on the device, so a player who did not sign out is let straight back in by
/// <see cref="TryResumeAsync"/>.
/// </summary>
public static class AccountService
{
    public const string AccountKey = "account";
    public const string SessionsKey = "login_sessions";
    public const int MaxSessionsKept = 20;

    /// <summary>The signed-in player's account, or null.</summary>
    public static AccountRecord Current { get; private set; }

    /// <summary>The session that started at this sign-in, or null.</summary>
    public static LoginSession CurrentSession { get; private set; }

    /// <summary>When this player last signed in before now (ISO-8601 UTC), or null on their first sign-in.
    /// The quick-login card shows it as "Last login 1 hour ago".</summary>
    public static string PreviousLoginAt { get; private set; }

    /// <summary>The signed-in player's 11-digit UID, or null.</summary>
    public static string Uid => Current?.uid;

    public static bool IsSignedIn => Current != null
        && UnityServices.State == ServicesInitializationState.Initialized
        && AuthenticationService.Instance.IsSignedIn;

    static Task initializing;

    // The username of a sign-up that worked but whose account record could not be saved yet.
    static string unsavedSignUp;

    public static async Task InitializeAsync()
    {
        if (UnityServices.State == ServicesInitializationState.Initialized) return;
        initializing ??= UnityServices.InitializeAsync();
        try
        {
            await initializing;
        }
        catch (Exception e)
        {
            initializing = null;
            throw new AccountException(AccountRules.NoConnection, e);
        }
    }

    // ------------------------------------------------------------------ register / login / resume
    public static async Task<AccountRecord> RegisterAsync(string username, string email, string password, string confirm)
    {
        var problem = AccountRules.CheckRegistration(username, email, password, confirm);
        if (problem != null) throw new AccountException(problem);

        await InitializeAsync();
        var auth = AuthenticationService.Instance;
        if (auth.IsSignedIn) auth.SignOut(true);

        // The username is already this player's if only the save failed last time. Logging in, rather than carrying on,
        // makes sure the password typed now is the one the account was made with.
        bool finishing = AccountRules.SameUsername(unsavedSignUp, username);
        try
        {
            if (finishing) await auth.SignInWithUsernamePasswordAsync(username.Trim(), password);
            else await auth.SignUpWithUsernamePasswordAsync(username.Trim(), password);
        }
        catch (RequestFailedException e)
        {
            throw new AccountException(Describe(e, registering: !finishing), e);
        }
        unsavedSignUp = username;

        try
        {
            // The player name is what other players see; it is optional, so a refusal does not stop the sign-up.
            await auth.UpdatePlayerNameAsync(username.Trim());
        }
        catch (RequestFailedException e)
        {
            Debug.LogWarning($"[Account] Could not set the player name: {e.Message}");
        }

        var now = Now();
        var account = new AccountRecord
        {
            uid = AccountRules.UidFromPlayerId(auth.PlayerId),
            playerId = auth.PlayerId,
            username = AccountRules.NormalizeUsername(username),
            email = AccountRules.NormalizeEmail(email),
            createdAt = now,
            lastLoginAt = now,
            loginCount = 1,
        };
        PreviousLoginAt = null;
        try
        {
            await SaveAsync(account, StartSession(account, new List<LoginSession>(), "register"));
        }
        catch (RequestFailedException e)
        {
            // Without this save the email is lost, so the player is not let in until it has worked.
            Current = null;
            CurrentSession = null;
            throw new AccountException("Your account was made, but its details couldn't be saved. Press Create again.", e);
        }
        unsavedSignUp = null;
        return account;
    }

    public static async Task<AccountRecord> LoginAsync(string username, string password)
    {
        var problem = AccountRules.CheckLogin(username, password);
        if (problem != null) throw new AccountException(problem);

        await InitializeAsync();
        var auth = AuthenticationService.Instance;
        if (auth.IsSignedIn) auth.SignOut(true);

        try
        {
            await auth.SignInWithUsernamePasswordAsync(username.Trim(), password);
        }
        catch (RequestFailedException e)
        {
            throw new AccountException(Describe(e, registering: false), e);
        }

        return await LoadAndStartSessionAsync("password");
    }

    /// <summary>Signs the player back in from the session token Unity cached on this device. False when there is
    /// none, it has expired, or it does not belong to a username/password account. Throws when there is one but it
    /// could not be used now (no connection, a server fault): it is kept, and works again next time.</summary>
    public static async Task<bool> TryResumeAsync()
    {
        await InitializeAsync();
        var auth = AuthenticationService.Instance;
        if (!auth.IsSignedIn)
        {
            // Without a cached token this call would create a brand-new anonymous player, so never make it blind.
            if (!auth.SessionTokenExists) return false;
            try
            {
                await auth.SignInAnonymouslyAsync();
            }
            catch (RequestFailedException e)
            {
                Debug.Log($"[Account] Saved session could not be resumed ({e.ErrorCode}): {e.Message}");
                // The SDK has already forgotten a session the server refuses. After any other failure the token is
                // still good: clearing it would cost the player their login for one launch without a signal.
                if (!auth.SessionTokenExists) return false;
                throw new AccountException(e.ErrorCode == AuthenticationErrorCodes.BannedUser
                    ? Describe(e, registering: false) : AccountRules.NoConnection, e);
            }
        }

        if (string.IsNullOrEmpty(auth.PlayerInfo?.Username))
        {
            // An anonymous player, not one of our accounts.
            auth.SignOut(true);
            return false;
        }

        try
        {
            await LoadAndStartSessionAsync("resume");
            return true;
        }
        catch (AccountException e)
        {
            Debug.LogWarning($"[Account] Signed in, but the account could not be loaded: {e.Message}");
            auth.SignOut();      // keeps the token
            throw;
        }
    }

    /// <summary>Closes the current session in the history, then signs out and forgets the cached token, so the
    /// next launch asks for the password again.</summary>
    public static async Task SignOutAsync()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized) return;
        var auth = AuthenticationService.Instance;

        if (auth.IsSignedIn && CurrentSession != null)
        {
            try
            {
                var sessions = await LoadSessionsAsync();
                var mine = sessions.Find(s => s.sessionId == CurrentSession.sessionId);
                if (mine != null)
                {
                    mine.endedAt = Now();
                    await CloudSaveService.Instance.Data.Player.SaveAsync(
                        new Dictionary<string, object> { { SessionsKey, sessions } });
                }
            }
            catch (Exception e)
            {
                // Signing out must still work offline; the session just stays open in the history.
                Debug.LogWarning($"[Account] Could not record the end of the session: {e.Message}");
            }
        }

        if (auth.IsSignedIn) auth.SignOut(true);
        else auth.ClearSessionToken();
        Current = null;
        CurrentSession = null;
        PreviousLoginAt = null;
    }

    /// <summary>This player's sign-ins, newest first.</summary>
    public static async Task<List<LoginSession>> LoadSessionsAsync()
    {
        try
        {
            var items = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { SessionsKey });
            return items.TryGetValue(SessionsKey, out var item)
                ? ReadHistory(() => item.Value.GetAs<List<LoginSession>>())
                : new List<LoginSession>();
        }
        catch (RequestFailedException e)
        {
            throw new AccountException("Couldn't load your login history.", e);
        }
    }

    // ------------------------------------------------------------------ internals
    /// <summary>The saved login history. It is only a record of sign-ins, so one that cannot be read counts as empty
    /// rather than keeping the player out.</summary>
    public static List<LoginSession> ReadHistory(Func<List<LoginSession>> read)
    {
        try
        {
            var list = read() ?? new List<LoginSession>();
            list.RemoveAll(s => s == null);
            return list;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Account] The login history could not be read: {e.Message}");
            return new List<LoginSession>();
        }
    }

    /// <summary>The saved account. One that cannot be read stops the login: going on would save a new one over it.</summary>
    public static AccountRecord ReadAccount(Func<AccountRecord> read)
    {
        try
        {
            return read();
        }
        catch (Exception e)
        {
            throw new AccountException("Your saved account can't be read. Ask the ELEV8 GAMES team for help.", e);
        }
    }

    static async Task<AccountRecord> LoadAndStartSessionAsync(string method)
    {
        var auth = AuthenticationService.Instance;
        AccountRecord account = null;
        List<LoginSession> sessions;
        try
        {
            var items = await CloudSaveService.Instance.Data.Player.LoadAsync(
                new HashSet<string> { AccountKey, SessionsKey });
            if (items.TryGetValue(AccountKey, out var a)) account = ReadAccount(() => a.Value.GetAs<AccountRecord>());
            sessions = items.TryGetValue(SessionsKey, out var s)
                ? ReadHistory(() => s.Value.GetAs<List<LoginSession>>())
                : new List<LoginSession>();
        }
        catch (RequestFailedException e)
        {
            throw new AccountException(AccountRules.NoConnection, e);
        }

        // The sign-up can succeed and the first save fail (the connection drops in between). Rebuild the record
        // rather than lock the player out; only the email is lost, and it can be asked for again.
        account ??= new AccountRecord
        {
            username = AccountRules.NormalizeUsername(auth.PlayerInfo?.Username),
            email = "",
            createdAt = auth.PlayerInfo?.CreatedAt?.ToUniversalTime().ToString("o") ?? Now(),
        };

        // The UID always comes from Authentication, never from what was saved.
        account.playerId = auth.PlayerId;
        account.uid = AccountRules.UidFromPlayerId(auth.PlayerId);
        // Accounts made before the 11-digit UID stored the raw PlayerId in their history; bring those up to date.
        foreach (var past in sessions) past.uid = account.uid;
        PreviousLoginAt = string.IsNullOrEmpty(account.lastLoginAt) ? null : account.lastLoginAt;
        account.lastLoginAt = Now();
        account.loginCount++;

        StartSession(account, sessions, method);
        unsavedSignUp = null;
        try
        {
            await SaveAsync(account, sessions);
        }
        catch (Exception e)
        {
            // The player is signed in and their account was read: a missed entry in the history must not keep them out.
            Debug.LogWarning($"[Account] Could not save this login: {e.Message}");
        }
        return account;
    }

    /// <summary>Makes this the signed-in player and puts the new session at the top of their history, which it returns.</summary>
    static List<LoginSession> StartSession(AccountRecord account, List<LoginSession> sessions, string method)
    {
        var session = new LoginSession
        {
            sessionId = Guid.NewGuid().ToString("N"),
            uid = account.uid,
            method = method,
            startedAt = account.lastLoginAt,
            platform = Application.platform.ToString(),
            device = SystemInfo.deviceModel,
            gameVersion = Application.version,
        };
        sessions.Insert(0, session);
        if (sessions.Count > MaxSessionsKept) sessions.RemoveRange(MaxSessionsKept, sessions.Count - MaxSessionsKept);

        Current = account;
        CurrentSession = session;
        Debug.Log($"[Account] Signed in via {method}");
        return sessions;
    }

    static Task SaveAsync(AccountRecord account, List<LoginSession> sessions) =>
        CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object>
        {
            { AccountKey, account },
            { SessionsKey, sessions },
        });

    static string Describe(RequestFailedException e, bool registering)
    {
        Debug.LogWarning($"[Account] {(registering ? "Sign-up" : "Login")} failed ({e.ErrorCode}): {e.Message}");
        return AccountRules.DescribeFailure(e.ErrorCode, e.Message + " " + e.InnerException?.Message, registering);
    }

    static string Now() => DateTime.UtcNow.ToString("o");
}
