// --------------------------------------------------------------------------------------------------------------------
// <copyright file="Program.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   A program to setup the database.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace DatabaseSetup;

/// <summary>
///     A program to setup the database.
/// </summary>
public static class Program
{
    /// <summary>
    ///     The <see cref="IUserRepository" />.
    /// </summary>
    private static IUserRepository? userRepository;

    /// <summary>
    ///     The <see cref="IDatabaseVersionRepository" />.
    /// </summary>
    private static IDatabaseVersionRepository? databaseVersionRepository;

    /// <summary>
    ///     The <see cref="IWhitelistRepository" />.
    /// </summary>
    private static IWhitelistRepository? whitelistRepository;

    /// <summary>
    ///     The <see cref="IBlacklistRepository" />.
    /// </summary>
    private static IBlacklistRepository? blacklistRepository;

    /// <summary>
    ///     The <see cref="IDatabaseHelper" />.
    /// </summary>
    private static IDatabaseHelper? databaseHelper;

    /// <summary>
    ///     The main method of the program.
    /// </summary>
    /// <returns>A <see cref="Task" /> representing any asynchronous operation.</returns>
    public static async Task Main()
    {
        var databaseSettings = new DatabaseConnectionSettings
        {
            Host = "localhost",
            Database = "mqtt",
            Port = 5432,
            Username = "postgres",
            Password = "postgres"
        };

        userRepository = new UserRepository(databaseSettings);
        databaseVersionRepository = new DatabaseVersionRepository(databaseSettings);
        whitelistRepository = new WhitelistRepository(databaseSettings);
        blacklistRepository = new BlacklistRepository(databaseSettings);
        databaseHelper = new DatabaseHelper(databaseSettings);

        Console.WriteLine("Delete database...");
        await databaseHelper.DeleteDatabase(databaseSettings.Database);

        Console.WriteLine("Create database...");
        await databaseHelper.CreateDatabase(databaseSettings.Database);

        Console.WriteLine("Setting up the database tables...");
        await databaseHelper.CreateAllTables(true);

        Console.WriteLine("Adding seed data...");
        await SeedData();

        Console.WriteLine("Press any key to close this window...");
        Console.ReadKey();
    }

    /// <summary>
    ///     Seeds the database with some data. Use this method to add custom data as needed.
    /// </summary>
    /// <returns>A <see cref="Task" /> representing any asynchronous operation.</returns>
    private static async Task SeedData()
    {
        var version = new DatabaseVersion { Number = 100, Name = "Sicario: 1.0.0", CreatedAt = DateTimeOffset.Now };
        await databaseVersionRepository!.InsertDatabaseVersion(version);

        var userId = Guid.NewGuid();

        var user = new User
        {
            Id = userId,
            UserName = "Hans",
            ClientId = "Hans",
            ValidateClientId = true,
            ThrottleUser = true,
            MonthlyByteLimit = 10000,
            CreatedAt = DateTimeOffset.Now
        };

        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, "Hans");
        await userRepository!.InsertUser(user);

        // Insert subscription blacklist and whitelist items
        await blacklistRepository!.InsertBlacklistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Subscribe,
            Value = "a"
        });

        await blacklistRepository.InsertBlacklistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Subscribe,
            Value = "b/+"
        });

        await blacklistRepository.InsertBlacklistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Subscribe,
            Value = "c/#"
        });

        await whitelistRepository!.InsertWhitelistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Subscribe,
            Value = "d"
        });

        await whitelistRepository.InsertWhitelistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Subscribe,
            Value = "e/+"
        });

        await whitelistRepository.InsertWhitelistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Subscribe,
            Value = "f/#"
        });

        // Insert publish blacklist and whitelist items
        await blacklistRepository.InsertBlacklistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Publish,
            Value = "g"
        });

        await blacklistRepository.InsertBlacklistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Publish,
            Value = "h/+"
        });

        await blacklistRepository.InsertBlacklistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Publish,
            Value = "i/#"
        });

        await whitelistRepository.InsertWhitelistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Publish,
            Value = "j"
        });

        await whitelistRepository.InsertWhitelistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Publish,
            Value = "k/+"
        });

        await whitelistRepository.InsertWhitelistItem(new BlacklistWhitelist
        {
            UserId = userId,
            Type = BlacklistWhitelistType.Publish,
            Value = "l/#"
        });
    }
}
