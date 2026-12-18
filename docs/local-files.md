# Local files and secrets

Three default parts keep values that must not be committed — connection strings, API keys, a developer's own settings — in the same per-user folder [`dotnet user-secrets`](https://learn.microsoft.com/aspnet/core/security/app-secrets) uses, and create them from templates that **are** committed. All three only act when a project (or the solution) opts in.

| Folder | Property |
| --- | --- |
| `%APPDATA%\Microsoft\UserSecrets\` (Windows), `~/.microsoft/usersecrets/` (Linux, macOS) | `DASDK_LocalSecretsBaseDirectory` |
| `<that folder>/<UserSecretsId>/` for a project | `LocalSecretsDir` |
| the templates: `.msbuild/.local/` under the repository root | `DASDK_Templates` |

The templates folder is `<root>/.msbuild/.local/`, where the root is the folder of the nearest `global.json` (else of the nearest `Directory.Build.props`) ([The repository root](./sdk.md#the-repository-root)); set `DASDK_Templates` above the `Sdk.props` import to use another folder. Commit the templates with placeholders only — they reach every clone; the real values live only in the per-user folder.

Releases before 11.0 kept the templates in `.toolkit/.local/` or `.mskit/.local/`. A repository that still has one of them and no `.msbuild/.local/` fails with [`DASDKCORE003`](./reference/codes.md#dasdkcore003) until you move the folder (`git mv .mskit/.local .msbuild/.local`) or set `DASDK_Templates` to it ([Migrating to the SDK](./migrating-to-sdk.md#5-move-the-local-files-delete-the-kit-folder)).

## Locals.Secrets — a project's `secrets.json`

A project with a [`UserSecretsId`](https://learn.microsoft.com/aspnet/core/security/app-secrets#enable-secret-storage) gets, on a developer machine:

1. the template `.msbuild/.local/<UserSecretsId>.secrets.json`, created as `{}` when missing;
2. `secrets.json` in its `LocalSecretsDir`, copied from the template when missing (your edits there are kept);
3. that file linked into the project as `appsettings.UserSecrets.json` (`UserSecretsLinkNamePrefix` changes the `appsettings` part), so it is one click away in the IDE.

| Property | Default | Effect |
| --- | --- | --- |
| `DASDK_CopyUserSecretsIdToOutput` | empty | `true` copies the file to the build output |
| `DASDK_CopyUserSecretsIdToPublish` | empty | `true` copies it to the publish output |
| `DASDK_CopySecretsToProject`, `CopySecretsToProjectFileName` | `false`, empty | copy the file into the project folder under that name — and **replace the project's `.gitignore`** with that one name |
| `DASDK_SecretsCleanUp` | `True` on CI | delete `secrets.json` before restore and build |

## Locals.DirectorySecrets — solution-wide MSBuild secrets

For values MSBuild itself needs (a private feed's key, a signing password), turn on a solution-level props or targets file in `Directory.Build.props`:

```xml
<PropertyGroup>
  <DASDK_UseSlnSecretsProps>True</DASDK_UseSlnSecretsProps>
</PropertyGroup>
```

On a developer machine every project then imports `<user-secrets folder>/<DASDK_SlnSecretsId>/Directory.Secrets.props` (`DASDK_UseSlnSecretsTargets` does the same for `Directory.Secrets.targets`, in the targets phase), created from `.msbuild/.local/Directory.Secrets.props` when missing; the template is created as an empty `<Project>` when it is missing too. A file created during a build is imported from the next one on.

| Property | Default | Effect |
| --- | --- | --- |
| `DASDK_SlnSecretsId` | `DASDK_SlnFileName` | The folder name under the user-secrets folder. It is empty when a project is built on its own rather than through its `.slnx`: set it in `Directory.Build.props` for such builds |
| `DASDK_UseSlnSecretsProps`, `DASDK_UseSlnSecretsTargets` | `False` | Turn the two files on |
| `DASDK_SlnSecretsCleanUp` | `True` on CI | Delete the two files before restore and build |

## Locals.Compile — source files that stay local

A `LocalCompile` item compiles a file that lives in the project's `LocalSecretsDir`, for code that differs per developer (a fake credential provider, a debug switch):

```xml
<ItemGroup>
  <LocalCompile Include="LocalSettings.cs" />
</ItemGroup>
```

The project needs a `UserSecretsId`. The file is copied from the template `.msbuild/.local/LocalCompile/LocalSettings.cs` when it is missing; when the template is missing too, the kit writes a stub (`namespace <RootNamespace>;`) to it. This runs on every build, CI included, so the template must compile on its own. `LocalCompileTemplateDir` moves the template folder.
