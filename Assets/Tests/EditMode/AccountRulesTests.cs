using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>What the register and login forms let through before anything reaches Unity Authentication.</summary>
public class AccountRulesTests
{
    const string GoodPassword = "Bangka#2026";

    [Test]
    public void A_complete_registration_passes()
    {
        Assert.IsNull(AccountRules.CheckRegistration("juan.dc", "juan@example.com", GoodPassword, GoodPassword));
    }

    [TestCase("", ExpectedResult = false)]
    [TestCase("ab", ExpectedResult = false)]
    [TestCase("abc", ExpectedResult = true)]
    [TestCase("abcdefghijklmnopqrst", ExpectedResult = true)]   // 20
    [TestCase("abcdefghijklmnopqrstu", ExpectedResult = false)] // 21
    [TestCase("rescuer_01", ExpectedResult = true)]
    [TestCase("a.b-c@d_e", ExpectedResult = true)]
    [TestCase("juan dela", ExpectedResult = false)]
    [TestCase("juan!", ExpectedResult = false)]
    [TestCase("ñino", ExpectedResult = false)]
    public bool Usernames_follow_unity_authentication_limits(string username)
    {
        return AccountRules.CheckUsername(username) == null;
    }

    [TestCase("juan@example.com", ExpectedResult = true)]
    [TestCase("  juan@example.com ", ExpectedResult = true)]
    [TestCase("juan@example", ExpectedResult = false)]
    [TestCase("juan.example.com", ExpectedResult = false)]
    [TestCase("juan @example.com", ExpectedResult = false)]
    [TestCase("", ExpectedResult = false)]
    public bool Email_must_look_like_an_address(string email)
    {
        return AccountRules.CheckEmail(email) == null;
    }

    [TestCase(GoodPassword, ExpectedResult = true)]
    [TestCase("Bk#2026", ExpectedResult = false)]       // 7 characters
    [TestCase("bangka#2026", ExpectedResult = false)]   // no uppercase
    [TestCase("BANGKA#2026", ExpectedResult = false)]   // no lowercase
    [TestCase("Bangka#Bangka", ExpectedResult = false)] // no number
    [TestCase("Bangka2026", ExpectedResult = false)]    // no symbol
    [TestCase("Aa1!aaaaaaaaaaaaaaaaaaaaaaaaaa", ExpectedResult = true)]   // 30
    [TestCase("Aa1!aaaaaaaaaaaaaaaaaaaaaaaaaaa", ExpectedResult = false)] // 31
    public bool Passwords_follow_unity_authentication_limits(string password)
    {
        return AccountRules.CheckPassword(password) == null;
    }

    [Test]
    public void Confirm_password_must_match()
    {
        Assert.AreEqual("Passwords don't match.",
            AccountRules.CheckRegistration("juan.dc", "juan@example.com", GoodPassword, GoodPassword + "x"));
    }

    [Test]
    public void The_first_problem_on_the_form_is_the_one_reported()
    {
        var problem = AccountRules.CheckRegistration("ab", "not-an-email", "short", "other");
        Assert.AreEqual(AccountRules.CheckUsername("ab"), problem);
    }

    [Test]
    public void Login_only_needs_both_fields_filled()
    {
        Assert.IsNotNull(AccountRules.CheckLogin("", "x"));
        Assert.IsNotNull(AccountRules.CheckLogin("juan", ""));
        Assert.IsNull(AccountRules.CheckLogin("juan", "anything"));
    }

    [TestCase("abc")]
    [TestCase("rescuer_01")]
    [TestCase("a.b-c@d_e")]
    [TestCase("juan@example.com")]
    public void A_username_that_can_register_can_log_in(string username)
    {
        Assert.IsNull(AccountRules.CheckUsername(username));
        Assert.IsNull(AccountRules.CheckLogin(username, GoodPassword));
    }

    [Test]
    public void An_email_that_cannot_be_a_username_is_explained()
    {
        StringAssert.Contains("username", AccountRules.CheckLogin("juan.delacruz@example.com", GoodPassword));
    }

    // The numbers are Unity's own (CommonErrorCodes, AuthenticationErrorCodes): this assembly does not see its packages.
    const int Unknown = 0, TransportError = 1, Timeout = 2, ServiceUnavailable = 3, InvalidParameters = 10002;

    [TestCase(TransportError)]
    [TestCase(Timeout)]
    [TestCase(ServiceUnavailable)]
    public void A_server_out_of_reach_is_never_called_a_wrong_password(int code)
    {
        Assert.AreEqual(AccountRules.NoConnection, AccountRules.DescribeFailure(code, "x", registering: false));
        Assert.AreEqual(AccountRules.NoConnection, AccountRules.DescribeFailure(code, "x", registering: true));
    }

    [TestCase(InvalidParameters, "", ExpectedResult = true)]
    [TestCase(Unknown, "{\"title\":\"WRONG_USERNAME_PASSWORD\",\"status\":401}", ExpectedResult = true)]
    [TestCase(Unknown, "Invalid username or password", ExpectedResult = true)]
    [TestCase(Unknown, "Failed to deserialize server response.", ExpectedResult = false)]
    [TestCase(Unknown, null, ExpectedResult = false)]
    public bool Only_a_refused_password_is_called_wrong(int code, string detail)
    {
        return AccountRules.DescribeFailure(code, detail, registering: false) == "Wrong username or password.";
    }

    [Test]
    public void Pressing_create_again_knows_the_same_username()
    {
        Assert.IsTrue(AccountRules.SameUsername("Juan.DC", " juan.dc "));
        Assert.IsFalse(AccountRules.SameUsername("juan.dc", "juan.dc2"));
        Assert.IsFalse(AccountRules.SameUsername(null, "juan.dc"));
        Assert.IsFalse(AccountRules.SameUsername(null, null));
    }

    [Test]
    public void A_history_that_cannot_be_read_counts_as_empty()
    {
        LogAssert.Expect(LogType.Warning, "[Account] The login history could not be read: broken");
        Assert.IsEmpty(AccountService.ReadHistory(() => throw new Exception("broken")));
        Assert.IsEmpty(AccountService.ReadHistory(() => null));
        Assert.AreEqual(1, AccountService.ReadHistory(() => new List<LoginSession> { null, new LoginSession() }).Count);
    }

    [Test]
    public void An_account_that_cannot_be_read_stops_the_login()
    {
        Assert.Throws<AccountException>(() => AccountService.ReadAccount(() => throw new Exception("broken")));
    }

    [TestCase("Xb5mQ1rT9vYk2LpZ8aWc3dEf4gHi")]
    [TestCase("a")]
    [TestCase("0000000000000000000000000000")]
    public void Uid_is_eleven_digits_with_no_leading_zero(string playerId)
    {
        var uid = AccountRules.UidFromPlayerId(playerId);
        Assert.AreEqual(AccountRules.UidDigits, uid.Length, uid);
        StringAssert.IsMatch("^[1-9][0-9]{10}$", uid);
    }

    [Test]
    public void Uid_is_the_same_every_time_for_the_same_player()
    {
        Assert.AreEqual(AccountRules.UidFromPlayerId("Xb5mQ1rT9vYk2LpZ8aWc3dEf4gHi"),
                        AccountRules.UidFromPlayerId("Xb5mQ1rT9vYk2LpZ8aWc3dEf4gHi"));
    }

    [Test]
    public void Different_players_get_different_uids()
    {
        var seen = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < 10000; i++)
            Assert.IsTrue(seen.Add(AccountRules.UidFromPlayerId("player-" + i)), "UID repeated at player " + i);
    }

    [Test]
    public void No_player_id_means_no_uid()
    {
        Assert.IsNull(AccountRules.UidFromPlayerId(null));
        Assert.IsNull(AccountRules.UidFromPlayerId(""));
    }

    [Test]
    public void Usernames_and_emails_are_stored_lower_case()
    {
        Assert.AreEqual("juan.dc", AccountRules.NormalizeUsername("  Juan.DC "));
        Assert.AreEqual("juan@example.com", AccountRules.NormalizeEmail("Juan@Example.COM "));
    }
}
