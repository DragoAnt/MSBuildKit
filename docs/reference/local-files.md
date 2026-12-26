# Locals: local files and secrets

The `Locals` module (on by default, `DASDK_Module_Locals`) keeps values that must not be committed — connection strings, API keys, a developer's own settings — in the same per-user folder [`dotnet user-secrets`](https://learn.microsoft.com/aspnet/core/security/app-secrets) uses, and create them from templates that **are** committed. It only acts when a project opts in.

| Folder | Property |
| --- | --- |
| `%APPDATA%\Microsoft\UserSecrets\` (Windows), `~/.microsoft/usersecrets/` (Linux, macOS) | `DASDK_LocalSecretsBaseDirectory` |
| `<that folder>/<UserSecretsId>/` for a project | `LocalSecretsDir` |
| the templates: `.msbuild/.local/` under the repository root | `DASDK_Templates` |

The templates folder is `<root>/.msbuild/.local/`, where the root is the folder of the nearest `global.json` (else of the nearest `Directory.Build.props`) ([The repository root](../concepts/sdk.md#the-repository-root)); set `DASDK_Templates` above the `Sdk.props` import to use another folder. Commit the templates with placeholders only — they reach every clone; the real values live only in the per-user folder.

The repository's own folder, `.msbuild/`, gets a `README.md` that says what it is (and links the SDK's docs; a company copy has [a text of its own](../how-tos/customizing.md#company-and-team-files)) the first time a developer build finds the folder without one (the feature `Core.LocalFolderReadme`); the SDK never changes the file once it exists, and `DASDK_LocalFolderReadme=false` stops it writing one. A company copy names the folder itself (`local-folder` in its configuration) ([Generating your own copy of the SDK](../how-tos/generate-sdk.md#the-configuration)).

Releases before 11.0 kept the templates in `.toolkit/.local/` or `.mskit/.local/`. A repository that still has one of them and no `.msbuild/.local/` fails with [`DASDKCORE003`](./codes.md#dasdkcore003) (the feature `Core.LegacyLocalFolders`) until you move the folder (`git mv .mskit/.local .msbuild/.local`) or set `DASDK_Templates` to it ([Migrating to the SDK](../how-tos/migrating-to-sdk.md#5-move-the-local-files-delete-the-kit-folder)).

## Secrets: a project's `secrets.json`

The feature `Locals.Secrets`.

A project with a [`UserSecretsId`](https://learn.microsoft.com/aspnet/core/security/app-secrets#enable-secret-storage) gets, on a developer machine:

1. the template `.msbuild/.local/<UserSecretsId>.secrets.json`, created as `{}` when missing;
2. `secrets.json` in its `LocalSecretsDir`, copied from the template when missing (your edits there are kept);
3. that file linked into the project as `appsettings.UserSecrets.json` (`UserSecretsLinkNamePrefix` changes the `appsettings` part), so it is one click away in the IDE.

| Property | Default | Effect |
| --- | --- | --- |
| `DASDK_CopyUserSecretsIdToOutput` | empty | `true` copies the file to the build output |
| `DASDK_CopyUserSecretsIdToPublish` | empty | `true` copies it to the publish output |
| `DASDK_CopySecretsToProject`, `CopySecretsToProjectFileName` | `false`, empty | copy the file into the project folder under that name, and add the name to the project's `.gitignore` |

No build changes or deletes a `secrets.json` that exists, on a developer machine or on a CI. A CI job that must leave none behind removes it in a step of its own.

## Compile: source files that stay local

The feature `Locals.Compile`.

A `LocalCompile` item compiles a file that lives in the project's `LocalSecretsDir`, for code that differs per developer (a fake credential provider, a debug switch):

```xml
<ItemGroup>
  <LocalCompile Include="LocalSettings.cs" />
</ItemGroup>
```

The project needs a `UserSecretsId`. The file is copied from the template `.msbuild/.local/LocalCompile/LocalSettings.cs` when it is missing; when the template is missing too, the kit writes a stub (`namespace <RootNamespace>;`) to it. This runs on every build, CI included, so the template must compile on its own. `LocalCompileTemplateDir` moves the template folder.
