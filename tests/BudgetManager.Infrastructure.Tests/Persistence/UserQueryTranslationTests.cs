using System.Data;
using System.Text.RegularExpressions;
using BudgetManager.Application.Enums;
using BudgetManager.Application.Features.User.Search;
using BudgetManager.Infrastructure.Persistence.Queries;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Persistence;

public sealed class UserQueryTranslationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SearchAsync_OnlyFiltersByActivationWhenRequested(bool? isActivated)
    {
        var commands = EmptyPage();
        await using var context = commands.CreateContext();
        var queries = new UserQueries(context, NullLogger<UserQueries>.Instance);
        var criteria = new PagedSearchCriteria(isActivated, null, null, null, null);

        await queries.SearchAsync(criteria, TestContext.Current.CancellationToken);

        Assert.Equal(3, commands.Calls.Count);
        Assert.DoesNotContain("WHERE", commands.Calls[0].Sql);
        Assert.All(commands.Calls.Skip(1), command =>
        {
            if (isActivated.HasValue)
            {
                Assert.Matches(@"WHERE (@\w+ = \[\w+\]\.\[EmailConfirmed\]|\[\w+\]\.\[EmailConfirmed\] = @\w+)", command.Sql);
                Assert.Contains(isActivated.Value, command.Parameters.Values);
            }
            else
            {
                Assert.DoesNotContain("WHERE", command.Sql);
                Assert.Empty(command.Parameters);
            }
        });
    }

    [Fact]
    public async Task SearchAsync_MatchesNamesEmailAndRolesWithEscapedSearchTerms()
    {
        var commands = EmptyPage();
        await using var context = commands.CreateContext();
        var queries = new UserQueries(context, NullLogger<UserQueries>.Instance);
        var criteria = new PagedSearchCriteria(null, "Audit_ EU", null, null, null);

        await queries.SearchAsync(criteria, TestContext.Current.CancellationToken);

        Assert.Equal(3, commands.Calls.Count);
        Assert.All(commands.Calls.Skip(1), command =>
        {
            Assert.Matches(@"\[UserName\] LIKE @\w+ ESCAPE N'\\' OR \[\w+\]\.\[LastName\] LIKE", command.Sql);
            Assert.Matches(@"\[LastName\] LIKE @\w+ ESCAPE N'\\' OR \[\w+\]\.\[FirstName\] LIKE", command.Sql);
            Assert.Matches(@"\[FirstName\] LIKE @\w+ ESCAPE N'\\' OR \[\w+\]\.\[Email\] LIKE", command.Sql);
            Assert.Matches(@"\[Email\] LIKE @\w+ ESCAPE N'\\' OR EXISTS", command.Sql);
            Assert.Contains("INNER JOIN [AspNetRoles]", command.Sql);
            Assert.Matches(@"\[UserId\] = \[\w+\]\.\[Id\] AND \[\w+\]\.\[Name\] LIKE @\w+ ESCAPE", command.Sql);
            Assert.Contains(@"%Audit\_%", command.Parameters.Values);
            Assert.Contains("%EU%", command.Parameters.Values);
        });
    }

    [Theory]
    [InlineData(UserSortField.Email, "Email")]
    [InlineData(UserSortField.FirstName, "FirstName")]
    [InlineData(UserSortField.LastName, "LastName")]
    [InlineData(UserSortField.IsActivated, "EmailConfirmed")]
    public async Task SearchAsync_OrdersByRequestedFieldAndBreaksTiesByUserId(UserSortField field, string column)
    {
        var commands = EmptyPage();
        await using var context = commands.CreateContext();
        var queries = new UserQueries(context, NullLogger<UserQueries>.Instance);
        var criteria = new PagedSearchCriteria(null, null, null, null, [new(field, SortDirection.Descending)]);

        await queries.SearchAsync(criteria, TestContext.Current.CancellationToken);

        var page = commands.Calls[2];
        Assert.Matches($@"ORDER BY \[\w+\]\.\[{column}\] DESC, \[\w+\]\.\[Id\](,|\s*\z)", page.Sql);
    }

    [Fact]
    public async Task SearchAsync_GroupsTheSortedRolesOfEachUserInOneResult()
    {
        var userId = Guid.NewGuid();
        var sentOn = new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero);
        var expiresOn = sentOn.AddHours(1);
        var rows = new DataTable();
        rows.Columns.Add("Id", typeof(Guid));
        rows.Columns.Add("Email", typeof(string));
        rows.Columns.Add("LastName", typeof(string));
        rows.Columns.Add("FirstName", typeof(string));
        rows.Columns.Add("EmailConfirmed", typeof(bool));
        rows.Columns.Add("ActivationEmailSentOn", typeof(DateTimeOffset));
        rows.Columns.Add("ActivationEmailExpiresOn", typeof(DateTimeOffset));
        rows.Columns.Add("RoleName", typeof(string));
        rows.Columns.Add("UserId", typeof(Guid));
        rows.Columns.Add("RoleId", typeof(Guid));
        rows.Columns.Add("JoinedRoleId", typeof(Guid));
        var administratorId = Guid.NewGuid();
        var userRoleId = Guid.NewGuid();
        rows.Rows.Add(userId, "alex@example.test", "Martin", "Alex", false, sentOn, expiresOn,
            "Administrator", userId, administratorId, administratorId);
        rows.Rows.Add(userId, "alex@example.test", "Martin", "Alex", false, sentOn, expiresOn,
            "User", userId, userRoleId, userRoleId);
        var commands = new InterceptedQueries();
        commands.AddScalar(1);
        commands.AddScalar(1);
        commands.AddRows(rows);
        await using var context = commands.CreateContext();
        var queries = new UserQueries(context, NullLogger<UserQueries>.Instance);

        var result = await queries.SearchAsync(new PagedSearchCriteria(null, null, null, null, null),
            TestContext.Current.CancellationToken);

        var user = Assert.Single(result.Results);
        Assert.Equal((userId, "alex@example.test", sentOn, expiresOn),
            (user.Id, user.Email, user.ActivationEmailSentOn, user.ActivationEmailExpiresOn));
        Assert.Equal(["Administrator", "User"], user.Roles);
        var sql = commands.Calls[2].Sql;
        Assert.Matches(@"COALESCE\(\[\w+\]\.\[Email\], N''\)", sql);
        Assert.Matches(@"ON \[\w+\]\.\[Id\] = \[\w+\]\.\[UserId\]", sql);
        var roleName = Regex.Match(sql, @"COALESCE\(\[\w+\]\.\[Name\], N''\) AS \[(\w+)\]");
        Assert.True(roleName.Success, sql);
        Assert.Matches($@"ORDER BY \[\w+\]\.\[Id\], \[\w+\]\.\[{roleName.Groups[1].Value}\](,|\s*\z)", sql);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetByIdAsync_ProjectsTheUserWithOptionalProfilePicture(bool hasPicture)
    {
        var id = Guid.NewGuid();
        byte[] content = [3, 5, 7];
        var rows = new DataTable();
        rows.Columns.Add("Id", typeof(Guid));
        rows.Columns.Add("UserName", typeof(string));
        rows.Columns.Add("LastName", typeof(string));
        rows.Columns.Add("FirstName", typeof(string));
        rows.Columns.Add("Email", typeof(string));
        rows.Columns.Add("EmailConfirmed", typeof(bool));
        rows.Columns.Add("PreferredCulture", typeof(string));
        rows.Columns.Add("PreferredTheme", typeof(string));
        rows.Columns.Add("Content", typeof(byte[]));
        rows.Columns.Add("ContentType", typeof(string));
        var email = hasPicture ? "alex@example.test" : string.Empty;
        rows.Rows.Add(id, email, "Martin", "Alex", email, true, "fr-FR", "dark",
            hasPicture ? content : DBNull.Value, hasPicture ? "image/webp" : DBNull.Value);
        var commands = new InterceptedQueries();
        commands.AddRows(rows);
        await using var context = commands.CreateContext();
        var queries = new UserQueries(context, NullLogger<UserQueries>.Instance);

        var user = await queries.GetByIdAsync(id, TestContext.Current.CancellationToken);

        Assert.NotNull(user);
        Assert.Equal((id, email, "Martin", "Alex", email, true, "fr-FR", "dark"),
            (user.Id, user.UserName, user.LastName, user.FirstName, user.Email, user.EmailConfirmed,
                user.PreferredCulture, user.PreferredTheme));
        Assert.Equal(hasPicture ? content : null, user.ProfilePictureContent);
        Assert.Equal(hasPicture ? "image/webp" : null, user.ProfilePictureContentType);
        var command = Assert.Single(commands.Calls);
        Assert.Matches(@"\[Id\] = @\w+", command.Sql);
        Assert.Contains(id, command.Parameters.Values);
        Assert.Matches(@"COALESCE\(\[\w+\]\.\[UserName\], N''\)", command.Sql);
        Assert.Matches(@"COALESCE\(\[\w+\]\.\[Email\], N''\)", command.Sql);
        Assert.Contains("[UserProfilePictures]", command.Sql);
        Assert.Matches(@"\[UserId\] = \[\w+\]\.\[Id\]|\[Id\] = \[\w+\]\.\[UserId\]", command.Sql);
    }

    [Fact]
    public async Task GetCompleteByIdAsync_WhenNoUserMatches_ReturnsNull()
    {
        var id = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddRows(new DataTable());
        await using var context = commands.CreateContext();
        var queries = new UserQueries(context, NullLogger<UserQueries>.Instance);

        var user = await queries.GetCompleteByIdAsync(id, TestContext.Current.CancellationToken);

        Assert.Null(user);
        var command = Assert.Single(commands.Calls);
        Assert.Matches(@"\[Id\] = @\w+", command.Sql);
        Assert.Contains(id, command.Parameters.Values);
        Assert.Contains("[UserProfilePictures]", command.Sql);
        Assert.Contains("INNER JOIN [AspNetRoles]", command.Sql);
        Assert.Contains("LEFT JOIN [AspNetUsers]", command.Sql);
        Assert.Matches(@"COALESCE\(\[\w+\]\.\[Name\], N''\)", command.Sql);
        Assert.Equal(2, Regex.Matches(command.Sql, @"\) AS \[\w+\] ON \[\w+\]\.\[Id\] = \[\w+\]\.\[UserId\]").Count);
        Assert.Matches(@"ORDER BY [^\r\n]*\[\w+\]\.\[c\], \[\w+\]\.\[UserId\], \[\w+\]\.\[RoleId\]\s*\z", command.Sql);
    }

    [Fact]
    public async Task GetCurrentAsync_UsesTheAuthenticatedIdAndIncludesOptionalPictureAndRoles()
    {
        var id = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddRows(new DataTable());
        await using var context = commands.CreateContext();
        var queries = new UserQueries(context, NullLogger<UserQueries>.Instance);

        var user = await queries.GetCurrentAsync(new TestCurrentUser(id), TestContext.Current.CancellationToken);

        Assert.Null(user);
        var command = Assert.Single(commands.Calls);
        Assert.Matches(@"\[Id\] = @\w+", command.Sql);
        Assert.Contains(id, command.Parameters.Values);
        Assert.Matches(@"COALESCE\(\[\w+\]\.\[Email\], N''\)", command.Sql);
        Assert.Matches(@"COALESCE\(\[\w+\]\.\[Name\], N''\)", command.Sql);
        Assert.Contains("INNER JOIN [AspNetRoles]", command.Sql);
        Assert.Contains("[UserProfilePictures]", command.Sql);
        Assert.Equal(3, Regex.Matches(command.Sql, @"\) AS \[\w+\] ON \[\w+\]\.\[Id\] = \[\w+\]\.\[UserId\]").Count);
        Assert.Matches(@"ORDER BY \[\w+\]\.\[Id\], \[\w+\]\.\[c\], \[\w+\]\.\[UserId\], \[\w+\]\.\[RoleId\]\s*\z", command.Sql);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetCurrentAsync_ProjectsTheRolesAndOptionalPicture(bool hasPicture)
    {
        var id = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        byte[] content = [1, 2, 3];
        var now = DateTimeOffset.UnixEpoch;
        // The query projects the optional picture twice, once for each selected picture field.
        object?[] picture = hasPicture ? [content, "image/webp", id, now, id, now, 1] : new object?[7];
        var commands = new InterceptedQueries();
        commands.AddRows(CreateRow([id, "Alex", "Martin", "alex@example.test", "+33612345678", "User",
            id, roleId, roleId, "fr-FR", "dark", .. picture, .. picture]));
        await using var context = commands.CreateContext();
        var queries = new UserQueries(context, NullLogger<UserQueries>.Instance);

        var user = await queries.GetCurrentAsync(new TestCurrentUser(id), TestContext.Current.CancellationToken);

        Assert.NotNull(user);
        Assert.Equal((id, "Alex", "Martin", "alex@example.test", "+33612345678", "fr-FR", "dark"),
            (user.Id, user.FirstName, user.LastName, user.Email, user.PhoneNumber, user.PreferredCulture, user.PreferredTheme));
        Assert.Equal(["User"], user.Roles);
        Assert.Equal(hasPicture ? content : null, user.ProfilePictureContent);
        Assert.Equal(hasPicture ? "image/webp" : null, user.ProfilePictureContentType);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetCompleteByIdAsync_PreservesIdentityFieldsAndOptionalPhotoAudit(bool hasPicture)
    {
        var id = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var now = DateTimeOffset.UnixEpoch;
        var email = hasPicture ? "alex@example.test" : null;
        byte[] content = [1, 2, 3];
        object?[] root = [id, 0, null, null, null, actorId, now, email, true, "Alex", "Martin",
            false, null, null, null, null, null, false, "fr-FR", "dark", null, false, actorId, now, email];
        // The optional audit users are absent. Their keys and all 24 non-key columns are null.
        object?[] auditUserColumns = new object?[24];
        object?[] pictureFields = hasPicture ? [content, "image/webp", actorId, now, actorId, now] : new object?[6];
        var commands = new InterceptedQueries();
        commands.AddRows(CreateRow([.. root, null, null, hasPicture ? id : null, null, null, "User", id, roleId, roleId,
            .. auditUserColumns, .. auditUserColumns, .. pictureFields, .. auditUserColumns, .. auditUserColumns,
            hasPicture ? 1 : null]));
        await using var context = commands.CreateContext();
        var queries = new UserQueries(context, NullLogger<UserQueries>.Instance);

        var user = await queries.GetCompleteByIdAsync(id, TestContext.Current.CancellationToken);

        Assert.NotNull(user);
        Assert.Equal((id, email ?? string.Empty, email ?? string.Empty), (user.Id, user.UserName, user.Email));
        Assert.Equal(["User"], user.Roles);
        if (hasPicture)
        {
            Assert.NotNull(user.ProfilePicture);
            Assert.Equal(content, user.ProfilePicture.Content);
            Assert.Equal(("image/webp", actorId, actorId.ToString(), now),
                (user.ProfilePicture.ContentType, user.ProfilePicture.CreatedBy, user.ProfilePicture.CreatedByName, user.ProfilePicture.CreatedOn));
        }
        else
        {
            Assert.Null(user.ProfilePicture);
        }
    }

    private static DataTable CreateRow(params object?[] values)
    {
        var rows = new DataTable();
        for (var index = 0; index < values.Length; index++)
            rows.Columns.Add($"Column{index}", values[index]?.GetType() ?? typeof(string));
        rows.Rows.Add(values);
        return rows;
    }

    private static InterceptedQueries EmptyPage()
    {
        var commands = new InterceptedQueries();
        commands.AddScalar(10);
        commands.AddScalar(0);
        commands.AddRows(new DataTable());
        return commands;
    }
}
