// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SqlStatementTests.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   A test class to test the SQL statements against the entities Dapper binds them to.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace TopicCheckerTest;

/// <summary>
///     A test class to test the SQL statements against the entities Dapper binds them to. Dapper resolves a parameter
///     by the property of the object handed to it and a column by the property of the type it materializes, both by
///     name. A statement that names something the entity does not have therefore fails at runtime against a real
///     database and nowhere else, which is exactly what these tests cover without needing one.
/// </summary>
[TestClass]
public class SqlStatementTests
{
    /// <summary>
    ///     Checks whether every parameter of the user insert statement exists on the user entity.
    /// </summary>
    [TestMethod]
    public void InsertUserOnlyUsesParametersTheUserEntityHas()
    {
        AssertParametersExistOn<User>(InsertStatements.InsertUser);
    }

    /// <summary>
    ///     Checks whether every parameter of the user update statement exists on the user entity.
    /// </summary>
    [TestMethod]
    public void UpdateUserOnlyUsesParametersTheUserEntityHas()
    {
        AssertParametersExistOn<User>(UpdateStatements.UpdateUser);
    }

    /// <summary>
    ///     Checks whether the user insert statement writes the password hash. A user that is created without it can
    ///     never log in.
    /// </summary>
    [TestMethod]
    public void InsertUserWritesThePasswordHash()
    {
        StringAssert.Contains(InsertStatements.InsertUser, "passwordhash");
        StringAssert.Contains(InsertStatements.InsertUser, "@PasswordHash");
    }

    /// <summary>
    ///     Checks whether the user update statement restricts itself to one row.
    /// </summary>
    [TestMethod]
    public void UpdateUserOnlyTouchesOneRow()
    {
        StringAssert.Contains(UpdateStatements.UpdateUser, "WHERE id = @Id");
    }

    /// <summary>
    ///     Checks whether the columns the user select statements read exist on the user entity.
    /// </summary>
    [TestMethod]
    public void TheUserSelectStatementsOnlyReadColumnsTheUserEntityHas()
    {
        AssertSelectedColumnsExistOn<User>(SelectStatements.SelectAllUsers);
        AssertSelectedColumnsExistOn<User>(SelectStatements.SelectUserById);
        AssertSelectedColumnsExistOn<User>(SelectStatements.SelectUserByUserName);
    }

    /// <summary>
    ///     Checks whether the columns the database version select statements read exist on the entity.
    /// </summary>
    [TestMethod]
    public void TheDatabaseVersionSelectStatementsOnlyReadColumnsTheEntityHas()
    {
        AssertSelectedColumnsExistOn<DatabaseVersion>(SelectStatements.SelectAllDatabaseVersions);
        AssertSelectedColumnsExistOn<DatabaseVersion>(SelectStatements.SelectDatabaseVersionById);
        AssertSelectedColumnsExistOn<DatabaseVersion>(SelectStatements.SelectDatabaseVersionByName);
    }

    /// <summary>
    ///     Asserts that every parameter of a statement exists as a property of the given type.
    /// </summary>
    /// <typeparam name="T">The type Dapper binds the parameters against.</typeparam>
    /// <param name="statement">The SQL statement to check.</param>
    private static void AssertParametersExistOn<T>(string statement)
    {
        var properties = typeof(T).GetProperties().Select(property => property.Name).ToList();

        foreach (Match match in Regex.Matches(statement, "@(?<name>[A-Za-z][A-Za-z0-9_]*)"))
        {
            var parameter = match.Groups["name"].Value;
            Assert.IsTrue(
                properties.Contains(parameter, StringComparer.OrdinalIgnoreCase),
                $"The statement uses the parameter @{parameter}, which {typeof(T).Name} does not have.");
        }
    }

    /// <summary>
    ///     Asserts that every column of the select list of a statement exists as a property of the given type.
    /// </summary>
    /// <typeparam name="T">The type Dapper materializes the rows into.</typeparam>
    /// <param name="statement">The SQL statement to check.</param>
    private static void AssertSelectedColumnsExistOn<T>(string statement)
    {
        var properties = typeof(T).GetProperties().Select(property => property.Name).ToList();
        var selectList = Regex.Match(statement, @"SELECT\s+(?<columns>.+?)\s+FROM", RegexOptions.Singleline);
        Assert.IsTrue(selectList.Success, $"The statement has no select list: {statement}");

        foreach (var column in selectList.Groups["columns"].Value.Split(',', StringSplitOptions.TrimEntries))
        {
            Assert.IsTrue(
                properties.Contains(column, StringComparer.OrdinalIgnoreCase),
                $"The statement reads the column {column}, which {typeof(T).Name} does not have.");
        }
    }
}
