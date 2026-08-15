// --------------------------------------------------------------------------------------------------------------------
// <copyright file="UserMapperTests.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   A test class to test the <see cref="UserMapper" /> class.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace TopicCheckerTest;

/// <summary>
///     A test class to test the <see cref="UserMapper" /> class. The mapping replaced AutoMapper, which mapped by
///     name, so a property that is added to one side and forgotten on the other is silently dropped now.
/// </summary>
[TestClass]
public class UserMapperTests
{
    /// <summary>
    ///     The timestamp used by the tests.
    /// </summary>
    private static readonly DateTimeOffset CreatedAt = new(2026, 8, 15, 10, 0, 0, TimeSpan.FromHours(2));

    /// <summary>
    ///     Checks whether every value of a user reaches the read data transfer object.
    /// </summary>
    [TestMethod]
    public void ToDtoReadUserMapsEveryValue()
    {
        var user = GetUser();

        var dto = user.ToDtoReadUser();

        Assert.AreEqual(user.Id, dto.Id);
        Assert.AreEqual(user.UserName, dto.UserName);
        Assert.AreEqual(user.ClientIdPrefix, dto.ClientIdPrefix);
        Assert.AreEqual(user.ClientId, dto.ClientId);
        Assert.AreEqual(user.ValidateClientId, dto.ValidateClientId);
        Assert.AreEqual(user.ThrottleUser, dto.ThrottleUser);
        Assert.AreEqual(user.MonthlyByteLimit, dto.MonthlyByteLimit);
        Assert.AreEqual(user.CreatedAt, dto.CreatedAt);
        Assert.AreEqual(user.DeletedAt, dto.DeletedAt);
        Assert.AreEqual(user.UpdatedAt, dto.UpdatedAt);
    }

    /// <summary>
    ///     Checks whether the password hash stays in the entity. It has no counterpart in the read data transfer
    ///     object, so it must never leave through the API.
    /// </summary>
    [TestMethod]
    public void ToDtoReadUserDoesNotCarryThePasswordHash()
    {
        var user = GetUser();

        var json = user.ToDtoReadUser().ToString();

        Assert.IsFalse(json.Contains("PasswordHash", StringComparison.OrdinalIgnoreCase), json);
        Assert.IsFalse(json.Contains(user.PasswordHash, StringComparison.Ordinal), json);
    }

    /// <summary>
    ///     Checks whether a collection of users is mapped completely and in order.
    /// </summary>
    [TestMethod]
    public void ToDtoReadUsersMapsEveryUser()
    {
        var first = GetUser();
        var second = GetUser();
        second.UserName = "Hans2";

        var dtos = new[] { first, second }.ToDtoReadUsers().ToList();

        Assert.AreEqual(2, dtos.Count);
        Assert.AreEqual("Hans", dtos[0].UserName);
        Assert.AreEqual("Hans2", dtos[1].UserName);
    }

    /// <summary>
    ///     Checks whether every value of the create data transfer object reaches the user.
    /// </summary>
    [TestMethod]
    public void ToUserMapsEveryValue()
    {
        var dto = new DtoCreateUpdateUser
        {
            UserName = "Hans",
            Password = "Hans",
            ClientIdPrefix = "Test_",
            ClientId = "Hans",
            ValidateClientId = true,
            ThrottleUser = true,
            MonthlyByteLimit = 10000,
            CreatedAt = CreatedAt,
            UpdatedAt = CreatedAt,
            DeletedAt = null
        };

        var user = dto.ToUser();

        Assert.AreEqual(dto.UserName, user.UserName);
        Assert.AreEqual(dto.ClientIdPrefix, user.ClientIdPrefix);
        Assert.AreEqual(dto.ClientId, user.ClientId);
        Assert.AreEqual(dto.ValidateClientId, user.ValidateClientId);
        Assert.AreEqual(dto.ThrottleUser, user.ThrottleUser);
        Assert.AreEqual(dto.MonthlyByteLimit, user.MonthlyByteLimit);
        Assert.AreEqual(dto.CreatedAt, user.CreatedAt);
        Assert.AreEqual(dto.UpdatedAt, user.UpdatedAt);
        Assert.AreEqual(dto.DeletedAt, user.DeletedAt);
    }

    /// <summary>
    ///     Checks whether the plain password stays out of the entity. The controller hashes it separately, a mapped
    ///     password would end up in the password hash column unhashed.
    /// </summary>
    [TestMethod]
    public void ToUserDoesNotMapThePlainPassword()
    {
        var dto = new DtoCreateUpdateUser
        {
            UserName = "Hans",
            Password = "Hans"
        };

        var user = dto.ToUser();

        Assert.AreEqual(string.Empty, user.PasswordHash);
    }

    /// <summary>
    ///     Checks whether a new user gets its own identifier. The create data transfer object has no identifier, so
    ///     the default of the entity has to provide one.
    /// </summary>
    [TestMethod]
    public void ToUserCreatesAnIdentifier()
    {
        var user = new DtoCreateUpdateUser { UserName = "Hans" }.ToUser();

        Assert.AreNotEqual(Guid.Empty, user.Id);
    }

    /// <summary>
    ///     Gets a user with every value set.
    /// </summary>
    /// <returns>A <see cref="User" /> with every value set.</returns>
    private static User GetUser()
    {
        return new User
        {
            UserName = "Hans",
            PasswordHash = "AQAAAAEAACcQAAAAEKsbxxvBm",
            ClientIdPrefix = "Test_",
            ClientId = "Hans",
            ValidateClientId = true,
            ThrottleUser = true,
            MonthlyByteLimit = 10000,
            CreatedAt = CreatedAt,
            UpdatedAt = CreatedAt,
            DeletedAt = null
        };
    }
}
