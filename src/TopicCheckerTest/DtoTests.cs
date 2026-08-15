// --------------------------------------------------------------------------------------------------------------------
// <copyright file="DtoTests.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   A test class to test the data transfer objects.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace TopicCheckerTest;

/// <summary>
///     A test class to test the data transfer objects. Their <c>ToString</c> serializes with Newtonsoft.Json and ends
///     up in the log, while the API serializes with System.Text.Json, so the two do not agree on everything.
/// </summary>
[TestClass]
public class DtoTests
{
    /// <summary>
    ///     Checks whether the password stays out of the log line of the create data transfer object. The property
    ///     carries the Newtonsoft attribute <c>JsonIgnore</c>, which its <c>ToString</c> honours.
    /// </summary>
    [TestMethod]
    public void TheStringRepresentationOfACreateUserHoldsNoPassword()
    {
        var dto = new DtoCreateUpdateUser
        {
            UserName = "Hans",
            Password = "SomePassword"
        };

        var json = dto.ToString();

        StringAssert.Contains(json, "Hans");
        Assert.IsFalse(json.Contains("SomePassword", StringComparison.Ordinal), json);
    }

    /// <summary>
    ///     Checks whether the password hash stays out of the log line of the user entity.
    /// </summary>
    [TestMethod]
    public void TheStringRepresentationOfAUserHoldsNoPasswordHash()
    {
        var user = new User
        {
            UserName = "Hans",
            PasswordHash = "SomeHash"
        };

        var json = user.ToString();

        StringAssert.Contains(json, "Hans");
        Assert.IsFalse(json.Contains("SomeHash", StringComparison.Ordinal), json);
    }

    /// <summary>
    ///     Checks the defaults of a new user. A user created through the REST API gets exactly these values for the
    ///     three settings the data transfer objects do not carry.
    /// </summary>
    [TestMethod]
    public void ANewUserStartsWithoutClientIdValidationAndWithoutThrottling()
    {
        var user = new User();

        Assert.IsFalse(user.ValidateClientId);
        Assert.IsFalse(user.ThrottleUser);
        Assert.IsNull(user.MonthlyByteLimit);
        Assert.AreEqual(string.Empty, user.ClientIdPrefix);
        Assert.AreEqual(string.Empty, user.ClientId);
    }

    /// <summary>
    ///     Checks whether two new users get different identifiers.
    /// </summary>
    [TestMethod]
    public void TwoNewUsersGetDifferentIdentifiers()
    {
        Assert.AreNotEqual(new User().Id, new User().Id);
    }
}
