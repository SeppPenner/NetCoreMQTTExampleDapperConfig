# Project rules for Claude

## What this is

NetCoreMQTTExampleDapperConfig is an example MQTT broker built on
[MQTTnet](https://github.com/dotnet/MQTTnet) that reads its users, their topic whitelists and topic
blacklists from a PostgreSQL database through [Dapper](https://stackexchange.github.io/Dapper/).
On top of the broker it exposes a REST API for user, whitelist and blacklist management, documented
with Swagger through NSwag. The repository is a code example, it is **not** published as a NuGet
package and there is **no** installer: no `GeneratePackageOnBuild`, no push script, no `.iss` file,
no `Setup` folder.

One solution `src/NetCoreMQTTExampleDapperConfig.sln` with exactly five projects:

- `src/NetCoreMQTTExampleDapperConfig/NetCoreMQTTExampleDapperConfig.csproj`, SDK
  `Microsoft.NET.Sdk.Web`, `OutputType` `Exe`. The host: `Program.cs` (Kestrel, Serilog, Windows
  service and systemd integration), `Startup.cs` (DI, Swagger, certificate), `MqttService.cs` (the
  broker itself as a `BackgroundService`), `LoggerConfig.cs`, the two extension classes
  `DateTimeExtensions.cs` and `DateTimeOffsetExtensions.cs`, and `Controllers/` with
  `UserController`, `WhitelistController`, `BlacklistController` plus
  `Controllers/Extensions/ControllerBaseExtensions.cs`.
- `src/Storage/Storage.csproj`, `OutputType` `Library`. The data layer: `Database/` holds the
  entities `User`, `BlacklistWhiteList`, `DatabaseVersion`, `Dto/` the transfer objects
  `DtoReadUser` and `DtoCreateUpdateUser`, `Mappings/UserMapper.cs` the manual mapping between
  them, `Enumerations/BlacklistWhitelistType.cs` the subscribe/publish discriminator,
  `Repositories/Interfaces` and `Repositories/Implementation` the repository pattern on top of
  `BaseRepository`, and `Statements/` seven static classes holding the raw SQL
  (`CreateStatements`, `DeleteStatements`, `DropStatements`, `ExistsStatements`,
  `InsertStatements`, `SelectStatements`, `UpdateStatements`). `DatabaseHelper.cs` plus
  `IDatabaseHelper.cs` create and drop the database and its tables, `DatabaseConnectionSettings.cs`
  and `MqttSettings.cs` are the two configuration objects.
- `src/TopicCheck/TopicCheck.csproj`, `OutputType` `Library`, a single static class `TopicChecker`
  with the single method `Regex` that matches an MQTT topic against an allowed topic pattern. No
  package references except GitVersion.
- `src/TopicCheckerTest/TopicCheckerTest.csproj`, MSTest, the only test project. The name is older
  than its content. `TopicCheckerTestsPlusOperator.cs`, `TopicCheckerTestsCrossOperator.cs`,
  `TopicCheckerTestsMultipleOperators.cs` and `TopicCheckerTestsWithoutOperators.cs` cover
  `TopicChecker.Regex`, `DateTimeOffsetExtensionsTests.cs` the end of the month and the time zone
  offset, `UserMapperTests.cs` the manual mapping, `SqlStatementTests.cs` the SQL statements against
  the entities Dapper binds them to, and `DtoTests.cs` the transfer objects. 37 tests in total. It
  references `TopicCheck`, `Storage` and the host project, and therefore carries the
  `Microsoft.AspNetCore.App` framework reference. Everything that needs a database or a running
  broker is still uncovered.
- `src/DatabaseSetup/DatabaseSetup.csproj`, `OutputType` `Exe`, a console program that drops and
  recreates the database, creates all tables and seeds one user `Hans` with password `Hans` plus
  twelve whitelist and blacklist entries `a` to `l`. Its connection settings are hard coded in
  `Program.cs`, they are not read from `appsettings.json`.

Repository root: `README.md` (the only user documentation, including the full table of topic
characters the broker supports), `Changelog.md`, `License.txt` (MIT), `.gitattributes` and
`.gitignore`. There is no `Updating.md`, no `HowToUse.md` and no screenshots.

## Build

```powershell
dotnet build src/NetCoreMQTTExampleDapperConfig.sln -c Release
```

```powershell
dotnet test src/NetCoreMQTTExampleDapperConfig.sln -c Release
```

- Single target framework `net10.0` in all five projects, no multi-targeting, no
  `RuntimeIdentifiers`. Nothing in the code is Windows specific, the host registers both
  `UseWindowsService` and `UseSystemd`.
- All build properties live directly in the five `.csproj` files and are duplicated there. There is
  **no** `Directory.Build.props` in this repository.
- `TreatWarningsAsErrors` is enabled in all projects, so every warning breaks the build, NuGet
  warnings (`NU****`) from restore included. A clean build reports zero warnings, keep it that way.
- `NU1803` (HTTP source usage during restore) is the one warning suppressed via `NoWarn`. Fix
  warnings instead of extending that list. `NuGetAudit` and `NuGetAuditMode=all` are on, so a
  vulnerable transitive package fails the build too.
- Versions come from GitVersion.MsBuild out of the git tags, for example `1.0.8-1` for the first
  commit after tag `1.0.8`. Never edit a version property or an assembly version by hand.
- Restore needs nuget.org. Several private feeds are configured globally on this machine
  (DevExpress, Telerik, a GitHub package feed). If one of them answers 404 for public packages,
  restore fails with `NU1301`. Then build with an explicit source:
  `dotnet build src/NetCoreMQTTExampleDapperConfig.sln --source https://api.nuget.org/v3/index.json`.
- `dotnet test` runs 37 tests, they need no network, no database and no fixture outside the
  repository: the topic checker is pure string handling, the mapper and the transfer objects are
  plain objects, and the SQL statements are compared against the entities by reflection instead of
  being executed. Never claim a test run happened without running it.
- Everything beyond `TopicChecker` needs a running PostgreSQL on `localhost:5432` with user
  `postgres` and password `postgres`, see `appsettings.json`. Without it the broker starts but
  every repository call fails. A behaviour change in the data layer or in `MqttService` therefore
  cannot be verified by the test suite, it needs a database and a real MQTT client.
- **Never verify against whatever answers on `localhost:5432`.** On a developer machine that is
  usually a real installed PostgreSQL holding real databases, and `DatabaseSetup` opens with
  `DROP DATABASE`. Start a throwaway container on a free port and point the host at it through
  environment variables, which leaves every tracked file untouched:

  ```powershell
  docker run -d --name mqtt-verify-pg -e POSTGRES_PASSWORD=postgres -e POSTGRES_USER=postgres -p 127.0.0.1:55432:5432 postgres:17-alpine
  $env:DatabaseConnectionSettings__Host = "127.0.0.1"
  $env:DatabaseConnectionSettings__Port = "55432"
  ```

  `DatabaseSetup` cannot be redirected that way, its settings are hard coded, so drive the
  repositories from a scratch console project that references `src/Storage/Storage.csproj` instead.
  Confirm which server you actually reached with `SELECT version()` and `SHOW data_directory`
  before running anything that writes.

## Code conventions

Follow the surrounding code, it is consistent throughout every file:

- File header comment block with `<copyright file="..." company="Hämmer Electronics">` and a
  `<summary>`, then the file-scoped namespace.
- XML doc comments on every type and every member, private members included, no exceptions.
  Implementations of an interface member additionally carry `<inheritdoc cref="..."/>` and
  `<seealso cref="..."/>` pointing at that interface.
- `Nullable`, `ImplicitUsings` and `LangVersion latest` are enabled.
- New `using` directives go into the `GlobalUsings.cs` of the respective project, inside the
  existing `#pragma warning disable IDE0065` block, never at the top of a file. The editorconfig
  requires usings inside the namespace (`csharp_using_directive_placement=inside_namespace:warning`),
  which global usings cannot satisfy, that is what the pragma is for. Do not add other pragmas
  except the `Serilog004` pair that already exists in `MqttService.LogMessage`. The comment text in
  the global usings blocks is German because Visual Studio generated it, leave it alone.
- Fields, properties, methods and events are always accessed with `this.` qualification
  (`dotnet_style_qualification_for_*` at severity `warning`).
- `src/.editorconfig` also enforces braces everywhere, no multiple blank lines, four spaces, CRLF,
  UTF-8, file scoped namespaces, `System` usings sorted first and `IDE0005` as warning. Analyzer
  warnings are fixed, not silenced.
- SQL never gets inlined at a call site. Every statement lives as a `const string` in the matching
  class under `src/Storage/Statements`.

## Known quirks

Do not silently "clean up" these, they are existing behaviour:

- **Kestrel serves the REST API, `MqttService` owns every MQTT endpoint.** `Program.cs` gives Kestrel
  exactly one endpoint, port 5000 for the API. All MQTT listening belongs to the `MqttServer` that
  `MqttService.StartMqttServer` builds through `MqttServerFactory`: the TLS endpoint on
  `MqttSettings.Port` (8883 by default) and, in a `DEBUG` build only, a plain endpoint on 1883 from
  `WithDefaultEndpoint()`. In `RELEASE` the `#if DEBUG` branch selects `WithoutDefaultEndpoint()`, so
  a release run listens on 5000 and 8883 and nothing else. That is why the project references
  `MQTTnet.Server` and not `MQTTnet.AspNetCore`: the ASP.NET Core integration (`UseMqtt()`,
  `AddMqttConnectionHandler()`) was removed because it built a second, unwired MQTT endpoint that
  applied none of the user, whitelist and blacklist checks.
- **Hand the encryption certificate to MQTTnet as an object, never as exported bytes.**
  `WithEncryptionCertificate` has an overload taking a `byte[]`. Feeding it
  `certificate.Export(X509ContentType.Pfx)` produces a PFX without a password whose private key
  Windows cannot use for server authentication, and every TLS handshake then dies server side with
  `CryptographicException: The requested object was not found` while the client only sees the
  connection being reset. Pass `this.certificate` directly.
- **The example certificate is self signed and valid until 2036-12-31.** It was regenerated in
  version 1.0.10.0, and the same three files now ship in the sibling repositories
  `NetCoreMQTTExampleIdentityConfig`, `NetCoreMQTTExampleJsonConfig` and
  `NetCoreMQTTExampleJsonConfigHashedPasswords`, so a client trusts one certificate for all four
  examples. Replacing it here means replacing it there as well. A client still has to trust
  it explicitly or skip validation, which is normal for a self signed example. Regenerating it means
  replacing all three tracked files `certificate.pfx`, `cert.pem` and `key.pem` together, with the
  openssl commands from the `README.md`, the subject
  `/C=DE/ST=BY/L=Test/O=Test/OU=Test/CN=Test/emailAddress=Test` and the password `test` that both
  `Startup` and the `README.md` hard code. In Git Bash the `-subj` argument needs
  `MSYS_NO_PATHCONV=1`, otherwise MSYS rewrites it into a Windows path.
- **A client identifier prefix is checked with `StartsWith`.** A user with a `ClientIdPrefix` and
  `ValidateClientId = true` used to be accepted with any client identifier at all, the prefix went
  into the session items but was never compared. `ValidateConnectionAsync` rejects a mismatch since
  version 1.0.10.0. `GetClientIdPrefix` still walks the prefixes of all users to find the session
  item of an already connected client, that is a different lookup and unrelated to this check.
- **The connection log never contains a password.** `MqttService.LogMessage(ValidatingConnectionEventArgs, bool)`
  writes `New connection: ...` for an accepted client and `Connection failed for clientId = ...` for
  a rejected one, and the `bool` says which of the two it is. Until version 1.0.10.0 that parameter
  was called `showPassword`, every rejection wrote the plaintext password into the log file next to
  the executable and every line started with `New connection`, so the log said nothing about the
  decision. Do not put the password back in for debugging.
- **A denied subscription is still acknowledged with `GrantedQoS0`.**
  `MqttService.InterceptSubscriptionAsync` sets `args.ProcessSubscription = false` but leaves the
  response reason code alone, so a client that subscribes to a blacklisted topic gets a positive ack
  and simply never receives anything. The restriction is enforced, only the ack is misleading.
- **The generated XML documentation file is tracked.** `DocumentationFile` points at
  `.\NetCoreMQTTExampleDapperConfig.xml`, inside the project folder, and that file is committed.
  Every build rewrites it, so it shows up in `git status` after a build. Commit the regenerated file
  together with the code change that caused it instead of reverting it.
- **The certificate in the repository is a checked in example.** `certificate.pfx`, `cert.pem` and
  `key.pem` sit next to the code, the password `test` is hard coded in `Startup.ConfigureServices`
  and documented in the `README.md`. `certificate.pfx` is copied to the output directory via
  `CopyToOutputDirectory=Always`. `.gitattributes` has no `*.pfx binary` rule, git detects it as
  binary through its own heuristic (`git ls-files --eol` reports `i/-text`), so no rule is needed
  as long as that stays true.
- **`DatabaseSetup` has its own hard coded connection settings.** It does not read
  `appsettings.json`, it builds a `DatabaseConnectionSettings` literal with `postgres`/`postgres` in
  `Program.cs`. Changing the connection in `appsettings.json` alone does not change what the setup
  program talks to.
- **The seed user is `Hans` with password `Hans`.** That is intentional for an example. The user is
  created with `ValidateClientId = true` and `ClientId = "Hans"`, so a client must connect with
  exactly that client id, and with `ThrottleUser = true` and `MonthlyByteLimit = 10000`, so it is
  locked after 10 kB in a month.
- **Throttling state lives in a static `MemoryCache`, not in the database.** `MqttService`
  accumulates the published bytes per client id in `MemoryCache.Default` with an expiry at the end
  of the current month. A restart of the broker resets every counter.
- **`DateTimeExtensions.GetTimeZoneOffset` asks the local time zone.** It returns
  `TimeZoneInfo.Local.GetUtcOffset` for the given date, daylight saving time included. Until version
  1.0.10.0 it returned a hard coded one or two hours, which is the Central European offset and wrong
  everywhere else. It is used only to compute the end of the month for the throttling cache.
- **`TopicChecker.Regex` matches against an explicit character class.** The `+` and `#` wildcards
  are replaced by a literal list of the allowed characters, which is exactly the table in the
  `README.md`. A topic containing a character outside that list never matches a wildcard. Extending
  the supported characters means changing both the two character classes in `TopicChecker.cs` and
  the table in the `README.md`.
- **AutoMapper is gone on purpose.** Commit `1993811` replaced it with the manual
  `Storage/Mappings/UserMapper.cs`. Do not reintroduce an object-to-object mapper, extend the
  mapper class instead.
- **`DtoCreateUpdateUser.Password` carries Newtonsoft's `[JsonIgnore]`.** The MVC pipeline is
  configured with `services.AddMvc()` and therefore serializes with `System.Text.Json`, which does
  not honour that attribute, so the property is part of the request and the response body. The
  `Newtonsoft.Json` package is referenced by `Storage` for the `StringEnumConverter` on
  `BlacklistWhitelistType`.
- **AppVeyor and Snyk badges without CI in the repository.** `README.md` links an AppVeyor build and
  a Snyk report that are configured outside of this repository. There is no `.github` folder and no
  pipeline file here.
- **`src/NetCoreMQTTExampleDapperConfig.sln.DotSettings`** is tracked and holds nothing but a
  ReSharper user dictionary (mostly lower case column names such as `clientidprefix`,
  `monthlybytelimit`, plus `H_00E4mmer` and the character class from `TopicChecker`). Leave it
  alone.
- **`.gitattributes` sets `* text=auto`** and every rule of the Visual Studio template below it is
  commented out. Any binary file that git's heuristic could get wrong needs its own rule.
- **`YamlDotNet` is referenced only to override a vulnerable version.** `NSwag.AspNetCore` 14.8.0
  pulls `YamlDotNet` 16.3.0 in through `NJsonSchema.Yaml`, which has a high severity advisory
  (GHSA-r5w3-c3gf-w53h). With `NuGetAudit` that fails restore. The explicit reference to 18.1.2
  lifts it. Drop it once NSwag depends on a fixed version, not before.

## Releasing

1. Make the change.
2. Add an entry at the top of `Changelog.md` in the existing format:
   `* **Version 1.0.8.0 (2026-08-14)** : Short description.`
3. Commit that, including the regenerated `NetCoreMQTTExampleDapperConfig.xml`.
4. Tag the commit with the plain version number, no `v` prefix (`1.0.8`, `1.0.7`, ...). The existing
   tags are lightweight tags, create new ones the same way. The oldest tag `1.0.0.0` has four parts,
   every tag since then has three, follow the newer form.
5. Push the commits and the tag.

The version in the `Changelog.md` has four parts (`1.0.8.0`), the tag has three (`1.0.8`).
GitVersion turns the tag into the assembly version, so an untagged commit produces something like
`1.0.8-1+Branch.master.Sha...`. There is no installer to build and no package to push, so the
release ends with the push.

## Git

- **Never amend a commit.** No `git commit --amend`, not for a typo in the message, not to add a
  forgotten file, not even when the commit is still local. Write a follow-up commit instead. The
  release versions come from tags on exact commits, an amended commit leaves its tag pointing at a
  commit that no longer exists in the branch.

## Writing style

- Commit messages are written **in English only**: short, precise subject line, explanatory body
  when needed.
- Code comments and comments in project files such as `.csproj` are **always English**, regardless
  of the language used in the conversation.
- **No em dashes or en dashes** (`—`, `–`), neither in prose, commit messages, code comments nor
  documentation. Use a regular hyphen, comma, colon, parentheses or a separate sentence.
- German texts (documentation, chat replies) always use real umlauts and ß, never ASCII
  transliterations such as `ae`, `oe`, `ue` or `ss`. Identifiers, file names and configuration keys
  stay unchanged where umlauts are technically undesirable.
