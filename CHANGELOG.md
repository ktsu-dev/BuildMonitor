## v1.7.19-pre.2 (prerelease)

Changes since v1.7.19-pre.1:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.7.19-pre.1 (prerelease)

Changes since v1.7.18:

- Bump the ktsu group with 7 updates (dependabot[bot])

## v1.7.18 (patch)

Changes since v1.7.17:

- Key a build's context menu and updating dot on its id, not its name (Claude)

## v1.7.18-pre.2 (prerelease)

Changes since v1.7.18-pre.1:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.7.18-pre.1 (prerelease)

Changes since v1.7.17:

- Bump Polyfill from 12.1.0 to 12.2.0 (dependabot[bot])
- Bump the ktsu group with 13 updates (dependabot[bot])

## v1.7.17 (patch)

Changes since v1.7.16:

- Merge remote-tracking branch 'origin/main' into fix/ado-pr-branch-428 (Claude)
- Merge remote-tracking branch 'origin/main' into fix/ado-pr-branch-428 (Claude)
- File an Azure DevOps pull-request build under its source branch [patch] (Claude)

## v1.7.16 (patch)

Changes since v1.7.15:

- Merge main into claude/ado-project-paging-321 (Claude)
- Merge main into claude/prune-detached-syncs-312 (Claude)
- Cover every not-found mapping in FindProjectAsync [patch] (Claude)
- Drive Azure DevOps discovery and owner lookup from tests [patch] (Claude)
- Read every page of Azure DevOps projects, and look an owner's project up by name [patch] (Claude)
- Stop polling the builds of an archived or removed repository [patch] (Claude)

## v1.7.15 (patch)

Changes since v1.7.14:

- Mask the Set Token and Set Owner Token prompts [patch] (Claude)

## v1.7.15-pre.1 (prerelease)

Changes since v1.7.14:

- Bump the ktsu group with 12 updates (dependabot[bot])

## v1.7.14 (patch)

Changes since v1.7.13:

- Split the prefixed glob word wrapping out of a nested ternary (Claude)
- Wrap a prefixed glob word so it matches anywhere in a column filter (Claude)
- Read the reset time through a pattern in the in-flight rate-limit test (Claude)
- Keep a GitHub rate limit when a request already in flight succeeds [patch] (Claude)
- Add a tracked project with TryAdd instead of a flag set in the factory [patch] (Claude)
- Track Azure DevOps projects through one tested helper [patch] (Claude)
- Take the new name of a renamed repository or project [patch] (Claude)
- Test the update pass and the poll order, not only the selectors (Claude)
- Poll builds and runs a column filter hides [patch] (Claude)
- Give the paging loop an explicit stop condition (Claude)
- Read every page of a run's jobs and a repository's workflows [patch] (Claude)
- Keep a branch's newest run whenever any of its runs is kept [patch] (Claude)
- Follow a build's new length once two newest runs agree [patch] (Claude)

## v1.7.14-pre.3 (prerelease)

Changes since v1.7.14-pre.2:

- Bump Polyfill from 12.0.0 to 12.1.0 (dependabot[bot])

## v1.7.14-pre.2 (prerelease)

Changes since v1.7.14-pre.1:

- Bump the ktsu group with 4 updates (dependabot[bot])

## v1.7.14-pre.1 (prerelease)

Changes since v1.7.13:

- Bump the system group with 2 updates (dependabot[bot])
- Bump the ktsu group with 19 updates (dependabot[bot])

## v1.7.13 (patch)

Changes since v1.7.12:

- Pin ConfigurationManager and Cryptography.Xml for Azure DevOps client 20 [patch] (matt-edmondson)
- Merge main into dependabot/nuget/microsoft-d1ebd956d8 (matt-edmondson)

## v1.7.12 (patch)

Changes since v1.7.11:

- ci: call the shared Update SDKs workflow instead of the inline script (#425) (matt-edmondson)

## v1.7.11 (patch)

Changes since v1.7.10:

- Read a GitHub run with a null head branch or name as completed [patch] (#403) (matt-edmondson)

## v1.7.11-pre.4 (prerelease)

Changes since v1.7.11-pre.3:

- Bump TestableIO.System.IO.Abstractions.TestingHelpers from 23.1.0 to 23.1.1 (dependabot[bot])

## v1.7.11-pre.3 (prerelease)

Changes since v1.7.11-pre.2:

- Bump TestableIO.System.IO.Abstractions.TestingHelpers from 23.0.1 to 23.1.0 (dependabot[bot])
- Bump Polyfill from 11.4.5 to 12.0.0 (dependabot[bot])

## v1.7.11-pre.2 (prerelease)

Changes since v1.7.11-pre.1:

- Bump TestableIO.System.IO.Abstractions.TestingHelpers from 23.0.0 to 23.0.1 (dependabot[bot])

## v1.7.11-pre.1 (prerelease)

Changes since v1.7.10:

- Bump the ktsu group with 13 updates (dependabot[bot])

## v1.7.10 (patch)

Changes since v1.7.9:

- [patch] Read a log error's message from where "error:" matched, not the first "error" in the line (#416) (matt-edmondson)

## v1.7.10-pre.2 (prerelease)

Changes since v1.7.10-pre.1:

- Bump MSTest.Sdk from 4.5.2 to 4.5.3 (dependabot[bot])

## v1.7.10-pre.1 (prerelease)

Changes since v1.7.9:

- Bump TestableIO.System.IO.Abstractions.TestingHelpers from 22.3.0 to 23.0.0 (dependabot[bot])
- Bump the ktsu group with 17 updates (dependabot[bot])

## v1.7.9 (patch)

Changes since v1.7.8:

- Report a token the secret store refuses to save or clear [patch] (#404) (matt-edmondson)

## v1.7.8 (patch)

Changes since v1.7.7:

- Show a run waiting for approval as neutral, not as a failure [patch] (#407) (matt-edmondson)
- Prune old runs after each build poll so stale branches stop keeping rows [patch] (#398) (matt-edmondson)

## v1.7.7 (patch)

Changes since v1.7.6:

- Stop polling a build at the running rate after its running run is deleted [patch] (#408) (matt-edmondson)
- Keep the rate limit budget when a response carries no rate limit headers [patch] (#409) (matt-edmondson)

## v1.7.6 (patch)

Changes since v1.7.5:

- Fetch a re-run's errors again when the new attempt fails too [patch] (#397) (matt-edmondson)
- Poll a build at its running or recent-failure rate whichever branch the run is on [patch] (#396) (matt-edmondson)

## v1.7.5 (patch)

Changes since v1.7.4:

- Find a case-variant header with FirstOrDefault rather than a loop that always exits (Claude)
- Filter the header scan with Where, per SonarCloud (Claude)
- Read GitHub rate-limit headers whatever their casing [patch] (Claude)

## v1.7.4 (patch)

Changes since v1.7.3:

- Honour Retry-After on a GitHub rate limit [patch] (matt-edmondson)
- Escape the branch name in GitHub branch URLs [patch] (matt-edmondson)

## v1.7.4-pre.8 (prerelease)

Changes since v1.7.4-pre.7:

- Bump MSTest.Sdk from 4.5.1 to 4.5.2 (dependabot[bot])

## v1.7.4-pre.7 (prerelease)

Changes since v1.7.4-pre.6:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.7.4-pre.6 (prerelease)

Changes since v1.7.4-pre.5:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.7.4-pre.5 (prerelease)

Changes since v1.7.4-pre.4:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.7.4-pre.4 (prerelease)

Changes since v1.7.4-pre.3:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.7.4-pre.3 (prerelease)

Changes since v1.7.4-pre.2:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.7.4-pre.2 (prerelease)

Changes since v1.7.4-pre.1:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.7.4-pre.1 (prerelease)

Changes since v1.7.3:

- Bump Polyfill from 11.4.4 to 11.4.5 (dependabot[bot])
- Bump the ktsu group with 7 updates (dependabot[bot])

## v1.7.3 (patch)

Changes since v1.7.2:

- Show no progress for a queued run, and its whole estimate as the ETA [patch] (Claude)
- Colour canceled runs dark gray instead of failure red [patch] (Claude)

## v1.7.2 (patch)

Changes since v1.7.1:

- Draw the History column newest first so clipping drops the oldest runs [patch] (Claude)

## v1.7.2-pre.1 (prerelease)

Changes since v1.7.1:

- Bump Polyfill from 11.4.3 to 11.4.4 (dependabot[bot])
- Bump the ktsu group with 9 updates (dependabot[bot])

## v1.7.1 (patch)

Changes since v1.7.0:

- Trim the gallery's empty space and fix two popups it shows (Claude)

## v1.7.0 (minor)

Changes since v1.6.0:

- Add a headless app gallery (Claude)
- Match whole segments when marking a build as updating, and count shared request keys [patch] (Claude)
- Drive the run-error fetch through a fake jobs client in tests (Claude)
- fix: give failed GitHub runs with no failed job an error, and stop re-fetching their jobs [patch] (Claude)
- fix: take a run's completion even when its finish time is older than the last in-progress poll [patch] (Claude)
- Test the status bar directly instead of extracting a per-provider method (Claude)
- Test the column filters through the table's own row checks (Claude)
- Cover both tooltip call sites with hover tests (Claude)
- fix: make Regex, Fuzzy and prefixed Glob column filters work [patch] (Claude)
- fix: show build-log and provider text in tooltips without printf formatting [patch] (Claude)
- fix: report a rejected Azure DevOps PAT as AuthFailed instead of faulting the update loop [patch] (Claude)
- Cover RefreshBuildData and the forced UpdateProgress in tests (Claude)
- fix: keep the Azure DevOps project-not-found error instead of clearing it [patch] (Claude)
- fix: make Refresh Build Data force the next poll instead of delaying it [patch] (Claude)
- fix: map Waiting/Pending workflow runs without an unhandled-status warning [patch] (Claude)
- refactor: guard discovery batches through SyncGuard.RunAllAsync [patch] (Claude)
- fix: keep the discovery change in place and cover RunSync [patch] (Claude)
- fix: keep polling intervals when a provider update throws [patch] (Claude)
- refactor: hand the Azure DevOps session back alongside its lease (matt-edmondson)
- Move CI onto the shared ci-shared.yml pipeline (Claude)
- fix: clear only the credential GitHub rejected, and stop treating a plain 403 as one [patch] (matt-edmondson)
- fix: keep a replaced Azure DevOps session open until its last holder releases it [patch] (matt-edmondson)

## v1.6.9 (patch)

Changes since v1.6.8:

- Match whole segments when marking a build as updating, and count shared request keys [patch] (Claude)

## v1.6.8 (patch)

Changes since v1.6.7:

- Drive the run-error fetch through a fake jobs client in tests (Claude)
- fix: give failed GitHub runs with no failed job an error, and stop re-fetching their jobs [patch] (Claude)

## v1.6.8-pre.1 (prerelease)

Changes since v1.6.7:

- Bump MSTest.Sdk from 4.4.1 to 4.5.1 (dependabot[bot])
- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.6.7 (patch)

Changes since v1.6.6:

- fix: take a run's completion even when its finish time is older than the last in-progress poll [patch] (Claude)

## v1.6.6 (patch)

Changes since v1.6.5:

- Test the status bar directly instead of extracting a per-provider method (Claude)
- Test the column filters through the table's own row checks (Claude)
- Cover both tooltip call sites with hover tests (Claude)
- fix: make Regex, Fuzzy and prefixed Glob column filters work [patch] (Claude)
- fix: show build-log and provider text in tooltips without printf formatting [patch] (Claude)
- fix: report a rejected Azure DevOps PAT as AuthFailed instead of faulting the update loop [patch] (Claude)

## v1.6.5 (patch)

Changes since v1.6.4:

- Cover RefreshBuildData and the forced UpdateProgress in tests (Claude)
- fix: keep the Azure DevOps project-not-found error instead of clearing it [patch] (Claude)
- fix: make Refresh Build Data force the next poll instead of delaying it [patch] (Claude)

## v1.6.4 (patch)

Changes since v1.6.3:

- fix: map Waiting/Pending workflow runs without an unhandled-status warning [patch] (Claude)

## v1.6.4-pre.2 (prerelease)

Changes since v1.6.4-pre.1:

- Bump Polyfill from 11.4.1 to 11.4.2 (dependabot[bot])
- Bump the ktsu group with 1 update (dependabot[bot])

## v1.6.4-pre.1 (prerelease)

Changes since v1.6.3:

- Bump the ktsu group with 4 updates (dependabot[bot])

## v1.6.3 (patch)

Changes since v1.6.2:

- refactor: guard discovery batches through SyncGuard.RunAllAsync [patch] (Claude)
- fix: keep the discovery change in place and cover RunSync [patch] (Claude)
- fix: keep polling intervals when a provider update throws [patch] (Claude)

## v1.6.2 (patch)

Changes since v1.6.1:

- Move CI onto the shared ci-shared.yml pipeline (Claude)

## v1.6.1 (patch)

Changes since v1.6.0:

- refactor: hand the Azure DevOps session back alongside its lease (matt-edmondson)
- fix: clear only the credential GitHub rejected, and stop treating a plain 403 as one [patch] (matt-edmondson)
- fix: keep a replaced Azure DevOps session open until its last holder releases it [patch] (matt-edmondson)

## v1.6.1-pre.1 (prerelease)

Changes since v1.6.0:

- Bump Polyfill from 11.4.0 to 11.4.1 (dependabot[bot])
- Bump ktsu.AppDataStorage and 17 others (dependabot[bot])

## v1.6.0 (minor)

Changes since v1.5.0:

- test: build request-outcome owners through their provider, against an in-memory store (Claude)
- fix: read tokens as empty when the secret store's type initializer failed [patch] (Claude)
- fix: read tokens as empty when the secret store's type initializer failed [patch] (Claude)
- test: build request-outcome owners through their provider, against an in-memory store (Claude)
- test: use Assert.HasCount for the collection-count assertions (Claude)
- chore: drop the unrelated .gitignore edit from this branch (Claude)
- test: cover the credential check that keeps an unconfigured provider offline (Claude)
- fix: serialize Azure DevOps client creation and hand callers a session [patch] (Claude)
- refactor: fold the three workflow actions into one, and cover it [patch] (Claude)
- fix: report a workflow action that the GitHub API refused as failed [patch] (Claude)
- feat: keep provider and owner access tokens in the OS secret store [minor] (Claude)
- Gate Dependabot auto-merge on CI actually being green (Claude)
- ci: adopt the consolidated .NET workflow [patch] (Claude)

## v1.5.19 (patch)

Changes since v1.5.18:

- Bump Polyfill from 11.3.0 to 11.4.0 (dependabot[bot])
- Bump the ktsu group with 8 updates (dependabot[bot])

## v1.5.18 (patch)

Changes since v1.5.17:

- Bump the ktsu group with 15 updates (dependabot[bot])

## v1.5.17 (patch)

Changes since v1.5.16:

- Bump MSTest.Sdk from 4.4.0 to 4.4.1 (dependabot[bot])
- Bump the ktsu group with 7 updates (dependabot[bot])

## v1.5.16 (patch)

Changes since v1.5.15:

- Bump the ktsu group with 13 updates (dependabot[bot])

## v1.5.15 (patch)

Changes since v1.5.14:

- Gate Dependabot auto-merge on CI actually being green (Claude)

## v1.5.14 (patch)

Changes since v1.5.13:

- Bump the ktsu group with 8 updates (dependabot[bot])

## v1.5.13 (patch)

Changes since v1.5.12:

- Bump the ktsu group with 16 updates (dependabot[bot])

## v1.5.12 (patch)

Changes since v1.5.11:

- ci: adopt the consolidated .NET workflow [patch] (Claude)

## v1.5.11 (patch)

Changes since v1.5.10:

- Bump Polyfill from 11.2.0 to 11.3.0 (dependabot[bot])
- Bump the ktsu group with 8 updates (dependabot[bot])

## v1.5.10 (patch)

Changes since v1.5.9:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.5.9 (patch)

Changes since v1.5.8:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.5.8 (patch)

Changes since v1.5.7:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.5.7 (patch)

Changes since v1.5.6:

- Bump the ktsu group with 7 updates (dependabot[bot])

## v1.5.6 (patch)

Changes since v1.5.5:

- Bump the ktsu group with 7 updates (dependabot[bot])

## v1.5.5 (patch)

Changes since v1.5.4:

- Bump MSTest.Sdk from 4.3.3 to 4.4.0 (dependabot[bot])
- Bump the ktsu group with 7 updates (dependabot[bot])

## v1.5.4 (patch)

Changes since v1.5.3:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.5.3 (patch)

Changes since v1.5.2:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.5.2 (patch)

No significant changes detected since v1.5.1.

## v1.5.1 (patch)

Changes since v1.5.0:

- Bump the ktsu group with 7 updates (dependabot[bot])

## v1.5.0 (minor)

Changes since v1.4.0:

- [minor] Add a test project (Claude)
- [patch] Validate the ImGuiTableColumn layout before reading it (Claude)
- ci: make the SonarQube quality gate opt in [patch] (matt-edmondson)
- ci: adopt the unified dotnet workflow [patch] (matt-edmondson)
- chore: store icon.png in LFS as .gitattributes declares (matt-edmondson)
- docs: scope build badge to the default branch (matt-edmondson)
- docs: correct README, DESCRIPTION and TAGS metadata (matt-edmondson)
- Stop Update SDKs failing when there is nothing to update (matt-edmondson)
- Fix build for ktsu.Sdk 2.26.1+: migrate file headers (IDE0073), normalize line endings to LF (IDE0055), and adopt ImGui suite 3.6.1 Palette and SearchBoxOptions APIs [patch] (matt-edmondson)
- Sync .github\workflows\dotnet.yml (KtsuTools)
- Sync .runsettings (KtsuTools)
- Sync .editorconfig (KtsuTools)
- Sync .gitattributes (KtsuTools)
- Sync global.json (KtsuTools)
- Sync .github\workflows\dotnet.yml (KtsuTools)
- fix: allow GitHub auth with token only (matt-edmondson)
- fix: remove obsolete SourceLink package versions (matt-edmondson)
- fix: replace audit suppression with explicit SqlClient version (matt-edmondson)
- Remove serena/cursor files (matt-edmondson)

## v1.4.20 (patch)

Changes since v1.4.19:

- ci: make the SonarQube quality gate opt in [patch] (matt-edmondson)
- ci: adopt the unified dotnet workflow [patch] (matt-edmondson)

## v1.4.19 (patch)

Changes since v1.4.18:

- Bump the ktsu group with 7 updates (dependabot[bot])

## v1.4.18 (patch)

No significant changes detected since v1.4.17.

## v1.4.17 (patch)

Changes since v1.4.16:

- Bump the ktsu group with 16 updates (dependabot[bot])

## v1.4.16 (patch)

Changes since v1.4.15:

- Bump the ktsu group with 17 updates (dependabot[bot])

## v1.4.15 (patch)

Changes since v1.4.14:

- chore: store icon.png in LFS as .gitattributes declares (matt-edmondson)
- docs: scope build badge to the default branch (matt-edmondson)
- docs: correct README, DESCRIPTION and TAGS metadata (matt-edmondson)

## v1.4.14 (patch)

Changes since v1.4.13:

- Stop Update SDKs failing when there is nothing to update (matt-edmondson)

## v1.4.13 (patch)

Changes since v1.4.12:

- Fix build for ktsu.Sdk 2.26.1+: migrate file headers (IDE0073), normalize line endings to LF (IDE0055), and adopt ImGui suite 3.6.1 Palette and SearchBoxOptions APIs [patch] (matt-edmondson)
- Sync .github\workflows\dotnet.yml (KtsuTools)
- Sync .runsettings (KtsuTools)
- Sync .editorconfig (KtsuTools)
- Sync .gitattributes (KtsuTools)
- Sync global.json (KtsuTools)
- Sync .github\workflows\dotnet.yml (KtsuTools)

## v1.4.12 (patch)

Changes since v1.4.11:

- Bump the ktsu group with 1 update (dependabot[bot])

## v1.4.11 (patch)

Changes since v1.4.10:

- Bump MSTest.Sdk from 4.2.3 to 4.3.0 (dependabot[bot])
- Bump the ktsu group with 7 updates (dependabot[bot])

## v1.4.10 (patch)

Changes since v1.4.9:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.4.9 (patch)

Changes since v1.4.8:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.4.8 (patch)

Changes since v1.4.7:

- Bump the ktsu group with 6 updates (dependabot[bot])

## v1.4.7 (patch)

Changes since v1.4.6:

- Bump the ktsu group with 7 updates (dependabot[bot])

## v1.4.6 (patch)

Changes since v1.4.5:

- Bump the ktsu group with 16 updates (dependabot[bot])

## v1.4.5 (patch)

Changes since v1.4.4:

- Bump the ktsu group with 9 updates (dependabot[bot])

## v1.4.4 (patch)

Changes since v1.4.3:

- Bump the ktsu group with 17 updates (dependabot[bot])

## v1.4.3 (patch)

Changes since v1.4.2:

- Bump the ktsu group with 8 updates (dependabot[bot])

## v1.4.2 (patch)

Changes since v1.4.1:

- fix: allow GitHub auth with token only (matt-edmondson)

## v1.4.2-pre.1 (prerelease)

Changes since v1.4.1:

- fix: allow GitHub auth with token only (matt-edmondson)

## v1.4.1 (patch)

Changes since v1.4.0:

- fix: remove obsolete SourceLink package versions (matt-edmondson)
- fix: replace audit suppression with explicit SqlClient version (matt-edmondson)
- Remove serena/cursor files (matt-edmondson)

## v1.4.0 (minor)

Changes since v1.3.0:

- Update package references and versions in project files (matt-edmondson)
- Enhance logging for build updates and visibility filtering in BuildMonitor (matt-edmondson)
- Add TAGS.md with NuGet package tags (matt-edmondson)
- Sync .github\workflows\dotnet.yml (KtsuTools)
- Add SonarLint configuration for connected mode (matt-edmondson)
- Enhance entity update strategy: implement GetOrAdd pattern for repositories, builds, and runs to ensure data consistency and prevent duplicates (matt-edmondson)
- Refactor repository and build creation logic in AzureDevOps and GitHub providers to ensure existing entries are updated or created as needed (matt-edmondson)
- Refactor Azure DevOps and GitHub providers for improved client management and error handling; update AppData and Build classes for better data structure usage (matt-edmondson)

## v1.3.18 (patch)

Changes since v1.3.17:

- Bump MSTest.Sdk from 4.2.1 to 4.2.2 (dependabot[bot])

## v1.3.17 (patch)

Changes since v1.3.16:

- Bump MSTest.Sdk from 4.1.0 to 4.2.1 (dependabot[bot])

## v1.3.16 (patch)

Changes since v1.3.15:

- Bump Humanizer.Core from 3.0.1 to 3.0.8 (dependabot[bot])

## v1.3.15 (patch)

Changes since v1.3.14:

- Bump Polyfill from 9.14.0 to 9.17.0 (dependabot[bot])

## v1.3.14 (patch)

Changes since v1.3.13:

- Bump the ktsu group with 2 updates (dependabot[bot])

## v1.3.13 (patch)

Changes since v1.3.12:

- Bump the ktsu group with 2 updates (dependabot[bot])

## v1.3.12 (patch)

Changes since v1.3.11:

- Bump Polyfill from 9.12.0 to 9.13.0 (dependabot[bot])
- Bump the ktsu group with 1 update (dependabot[bot])

## v1.3.11 (patch)

Changes since v1.3.10:

- Bump the ktsu group with 1 update (dependabot[bot])

## v1.3.10 (patch)

Changes since v1.3.9:

- Bump Polyfill from 9.11.0 to 9.12.0 (dependabot[bot])
- Bump the ktsu group with 2 updates (dependabot[bot])

## v1.3.9 (patch)

Changes since v1.3.8:

- Bump Polyfill from 9.10.0 to 9.11.0 (dependabot[bot])
- Bump the ktsu group with 1 update (dependabot[bot])

## v1.3.8 (patch)

Changes since v1.3.7:

- Bump the ktsu group with 2 updates (dependabot[bot])

## v1.3.7 (patch)

Changes since v1.3.6:

- Bump Polyfill from 9.9.0 to 9.10.0 (dependabot[bot])

## v1.3.6 (patch)

Changes since v1.3.5:

- Bump the ktsu group with 1 update (dependabot[bot])

## v1.3.5 (patch)

Changes since v1.3.4:

- Bump the ktsu group with 1 update (dependabot[bot])

## v1.3.4 (patch)

Changes since v1.3.3:

- Sync .github\workflows\dotnet.yml (KtsuTools)

## v1.3.4-pre.1 (prerelease)

Changes since v1.3.3:

- Sync .github\workflows\dotnet.yml (KtsuTools)

## v1.3.3 (patch)

Changes since v1.3.2:

- Add SonarLint configuration for connected mode (matt-edmondson)

## v1.3.2 (patch)

Changes since v1.3.1:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])

## v1.3.2-pre.1 (prerelease)

Changes since v1.3.1:

- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])

## v1.3.1 (patch)

Changes since v1.3.0:

- Enhance entity update strategy: implement GetOrAdd pattern for repositories, builds, and runs to ensure data consistency and prevent duplicates (matt-edmondson)
- Refactor repository and build creation logic in AzureDevOps and GitHub providers to ensure existing entries are updated or created as needed (matt-edmondson)

## v1.3.0 (minor)

Changes since v1.2.0:

- Enhance architecture documentation: update provider support, add adaptive pacing details, and clarify error handling (matt-edmondson)
- Add .gitignore and project configuration; enhance repository handling in BuildMonitor (matt-edmondson)
- Enhance build status display with radial progress indicators and adjust column widths (matt-edmondson)
- Remove legacy build scripts (matt-edmondson)
- Add logging and fix an issue where github repos would be fetched for the wrong owners (matt-edmondson)
- Enhance winget manifest update script by restoring packages for SDK properties and improving packageId resolution logic (matt-edmondson)
- Enhance build visibility checks and update filtering logic for runs and builds (matt-edmondson)
- Add Next Update column to build table and enhance BuildSync with progress tracking (matt-edmondson)
- Fix winget manafest generator (matt-edmondson)
- Implement budget-based request prioritization for builds and runs, enhancing update logic and efficiency (matt-edmondson)
- Enhance sync management by adding orphan detection for builds and runs, improving cleanup logic and update conditions (matt-edmondson)
- Implement branch-specific duration estimation and add DurationEstimator class for improved accuracy (matt-edmondson)
- Add Estimate column and update related rendering logic in BuildMonitor (matt-edmondson)
- Refactor GitHub client management to use owner-specific instances for improved concurrency handling (matt-edmondson)
- Refactor GitHub client credential updates to use owner-specific tokens in request methods (matt-edmondson)
- Add owner-specific token management and related UI updates for GitHub provider (matt-edmondson)
- Refactor project references to package references for ImGui components (matt-edmondson)
- Add functionality to display empty repositories and implement related filtering logic (matt-edmondson)
- Implement logging system and enhance GitHub provider with detailed logging for owner discovery and repository updates (matt-edmondson)
- Enhance owner tab management by creating tabs based on provider type and updating tab visibility logic (matt-edmondson)
- Add owner tab filtering functionality and update related UI components (matt-edmondson)
- Add filtering options for owner and repository in AppData, enhance Azure DevOps and GitHub provider menus, and implement project discovery functionality (matt-edmondson)
- Refactor Azure DevOps provider to streamline status handling and remove unused variable (matt-edmondson)
- Enhance error handling in Azure DevOps provider and update package vulnerability suppression (matt-edmondson)
- Update project to target .NET 10.0 and adjust package versions (matt-edmondson)
- Enhance CLAUDE.md with context menu actions and provider status tracking details (matt-edmondson)
- Refactor GitHub API methods for improved readability and error handling (matt-edmondson)
- rate limit display (matt-edmondson)
- update deps (matt-edmondson)
- Fix an issue where token would get erased when you were rate limited (matt-edmondson)
- Allow concurrent requests (matt-edmondson)
- Enhance ClearData method to clear repositories for each owner (matt-edmondson)
- Remove .github\workflows\project.yml (matt-edmondson)
- Enhance error handling by fetching job logs for detailed error messages in GitHub builds (matt-edmondson)
- Make error display text clickable with unique widget ID (matt-edmondson)
- Add error handling and display for build runs (matt-edmondson)
- Add LastRun column to BuildMonitor table and update Strings (matt-edmondson)
- Add persistence for column filters (matt-edmondson)
- Refactor column width handling to use a dictionary and improve width retrieval logic in build monitor (matt-edmondson)
- Validate column widths before saving to prevent corrupted values in build monitor (matt-edmondson)
- Refactor SaveColumnWidths method to use ImGuiTablePtr for column width retrieval (matt-edmondson)
- Set search box widths to dynamic sizing in build monitor table (matt-edmondson)
- Fix progress bar width in build monitor to allow for dynamic sizing (matt-edmondson)
- Fix color indicator logic for build status in the build monitor (matt-edmondson)
- Implement dynamic column width management in build monitor table (matt-edmondson)
- Refactor ClearData method to use expression-bodied member syntax (matt-edmondson)
- Add build updating indicator to the build monitor (matt-edmondson)
- Add Clear Data functionality to the build monitor (matt-edmondson)
- Add imgui.ini to .gitignore to exclude ImGui configuration files (matt-edmondson)
- Add branch filtering to build monitor and update related structures (matt-edmondson)
- Add handling for archived repositories in GitHub provider (matt-edmondson)
- Refactor classes to use SemanticString for type safety and improve code clarity (matt-edmondson)
- Refactor project files to manage package versions centrally and update SDK references (matt-edmondson)
- Update README.md to clarify NuGetApiKey parameter as optional for publishing (matt-edmondson)
- Add GitHub Actions workflow to update ktsu SDKs weekly (matt-edmondson)
- Add CLAUDE.md for project guidance and architecture overview (matt-edmondson)
- Update .editorconfig, .gitignore, and .runsettings for improved settings and new files; modify PSBuild.psm1 for enhanced functionality and error handling. (matt-edmondson)
- Update ktsu.AppDataStorage package version to 1.15.5 (matt-edmondson)
- Remove Directory.Build.props and Directory.Build.targets files; add copyright notices to BuildMonitor source files. (matt-edmondson)
- Update DESCRIPTION.md to clarify application purpose and modify BuildMonitor.csproj to use ktsu.Sdk.App/1.8.0 (matt-edmondson)
- Update README to match standard template format (matt-edmondson)
- Update packages (matt-edmondson)

## v1.2.30 (patch)

Changes since v1.2.29:

- Enhance build status display with radial progress indicators and adjust column widths (matt-edmondson)

## v1.2.29 (patch)

Changes since v1.2.28:

- Remove legacy build scripts (matt-edmondson)

## v1.2.28 (patch)

Changes since v1.2.27:

- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync global.json (ktsu[bot])
- Bump the microsoft group with 2 updates (dependabot[bot])
- Bump the ktsu group with 4 updates (dependabot[bot])
- Bump the ktsu group with 4 updates (dependabot[bot])

## v1.2.28-pre.2 (prerelease)

Changes since v1.2.28-pre.1:

- Bump the microsoft group with 2 updates (dependabot[bot])
- Bump the ktsu group with 4 updates (dependabot[bot])

## v1.2.28-pre.1 (prerelease)

Changes since v1.2.27:

- Bump the ktsu group with 4 updates (dependabot[bot])

## v1.2.27 (patch)

Changes since v1.2.26:

- Add logging and fix an issue where github repos would be fetched for the wrong owners (matt-edmondson)

## v1.2.27-pre.1 (prerelease)

Changes since v1.2.26:

- Bump the ktsu group with 1 update (dependabot[bot])

## v1.2.26 (patch)

Changes since v1.2.25:

- Enhance winget manifest update script by restoring packages for SDK properties and improving packageId resolution logic (matt-edmondson)
- Enhance build visibility checks and update filtering logic for runs and builds (matt-edmondson)

## v1.2.25 (patch)

Changes since v1.2.24:

- Add Next Update column to build table and enhance BuildSync with progress tracking (matt-edmondson)

## v1.2.24 (patch)

Changes since v1.2.23:

- Fix winget manafest generator (matt-edmondson)

## v1.2.24-pre.5 (prerelease)

Changes since v1.2.24-pre.4:

- Bump Polyfill from 9.8.0 to 9.8.1 (dependabot[bot])
- Bump MSTest.Sdk from 4.0.2 to 4.1.0 (dependabot[bot])

## v1.2.24-pre.4 (prerelease)

Changes since v1.2.24-pre.3:

- Bump the ktsu group with 4 updates (dependabot[bot])

## v1.2.24-pre.3 (prerelease)

Changes since v1.2.24-pre.2:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync scripts\PSBuild.psm1 (ktsu[bot])

## v1.2.24-pre.2 (prerelease)

Changes since v1.2.24-pre.1:

- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync global.json (ktsu[bot])

## v1.2.24-pre.1 (prerelease)

Changes since v1.2.23:

- Bump Polyfill from 9.7.7 to 9.8.0 (dependabot[bot])
- Bump the ktsu group with 5 updates (dependabot[bot])

## v1.2.23 (patch)

Changes since v1.2.22:

- Implement budget-based request prioritization for builds and runs, enhancing update logic and efficiency (matt-edmondson)

## v1.2.22 (patch)

Changes since v1.2.21:

- Enhance sync management by adding orphan detection for builds and runs, improving cleanup logic and update conditions (matt-edmondson)
- Implement branch-specific duration estimation and add DurationEstimator class for improved accuracy (matt-edmondson)
- Add Estimate column and update related rendering logic in BuildMonitor (matt-edmondson)

## v1.2.21 (patch)

Changes since v1.2.20:

- Refactor GitHub client management to use owner-specific instances for improved concurrency handling (matt-edmondson)

## v1.2.20 (patch)

Changes since v1.2.19:

- Refactor GitHub client credential updates to use owner-specific tokens in request methods (matt-edmondson)

## v1.2.19 (patch)

Changes since v1.2.18:

- Add owner-specific token management and related UI updates for GitHub provider (matt-edmondson)

## v1.2.18 (patch)

Changes since v1.2.17:

- Refactor project references to package references for ImGui components (matt-edmondson)
- Add functionality to display empty repositories and implement related filtering logic (matt-edmondson)
- Implement logging system and enhance GitHub provider with detailed logging for owner discovery and repository updates (matt-edmondson)
- Enhance owner tab management by creating tabs based on provider type and updating tab visibility logic (matt-edmondson)
- Add owner tab filtering functionality and update related UI components (matt-edmondson)

## v1.2.17 (patch)

Changes since v1.2.16:

- Add filtering options for owner and repository in AppData, enhance Azure DevOps and GitHub provider menus, and implement project discovery functionality (matt-edmondson)

## v1.2.16 (patch)

Changes since v1.2.15:

- Refactor Azure DevOps provider to streamline status handling and remove unused variable (matt-edmondson)
- Enhance error handling in Azure DevOps provider and update package vulnerability suppression (matt-edmondson)

## v1.2.15 (patch)

Changes since v1.2.14:

- Update project to target .NET 10.0 and adjust package versions (matt-edmondson)
- Enhance CLAUDE.md with context menu actions and provider status tracking details (matt-edmondson)
- Refactor GitHub API methods for improved readability and error handling (matt-edmondson)

## v1.2.14 (patch)

Changes since v1.2.13:

- rate limit display (matt-edmondson)
- update deps (matt-edmondson)

## v1.2.14-pre.3 (prerelease)

Changes since v1.2.14-pre.2:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync global.json (ktsu[bot])
- Sync COPYRIGHT.md (ktsu[bot])

## v1.2.14-pre.2 (prerelease)

Changes since v1.2.14-pre.1:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync scripts\PSBuild.psm1 (ktsu[bot])

## v1.2.14-pre.1 (prerelease)

Changes since v1.2.13:

- Sync scripts\update-winget-manifests.ps1 (ktsu[bot])
- Sync global.json (ktsu[bot])
- Sync COPYRIGHT.md (ktsu[bot])

## v1.2.13 (patch)

Changes since v1.2.12:

- Fix an issue where token would get erased when you were rate limited (matt-edmondson)

## v1.2.12 (patch)

Changes since v1.2.11:

- Allow concurrent requests (matt-edmondson)

## v1.2.11 (patch)

Changes since v1.2.10:

- Enhance ClearData method to clear repositories for each owner (matt-edmondson)
- Remove .github\workflows\project.yml (matt-edmondson)

## v1.2.10 (patch)

Changes since v1.2.9:

- Enhance error handling by fetching job logs for detailed error messages in GitHub builds (matt-edmondson)
- Make error display text clickable with unique widget ID (matt-edmondson)
- Add error handling and display for build runs (matt-edmondson)

## v1.2.9 (patch)

Changes since v1.2.8:

- Add LastRun column to BuildMonitor table and update Strings (matt-edmondson)

## v1.2.9-pre.3 (prerelease)

Changes since v1.2.9-pre.2:

- Bump the ktsu group with 3 updates (dependabot[bot])

## v1.2.9-pre.2 (prerelease)

Changes since v1.2.9-pre.1:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync global.json (ktsu[bot])

## v1.2.9-pre.1 (prerelease)

Changes since v1.2.8:

- Sync .github\workflows\dotnet.yml (ktsu[bot])

## v1.2.8 (patch)

Changes since v1.2.7:

- Add persistence for column filters (matt-edmondson)

## v1.2.7 (patch)

Changes since v1.2.6:

- Refactor column width handling to use a dictionary and improve width retrieval logic in build monitor (matt-edmondson)
- Validate column widths before saving to prevent corrupted values in build monitor (matt-edmondson)
- Refactor SaveColumnWidths method to use ImGuiTablePtr for column width retrieval (matt-edmondson)
- Set search box widths to dynamic sizing in build monitor table (matt-edmondson)
- Fix progress bar width in build monitor to allow for dynamic sizing (matt-edmondson)
- Fix color indicator logic for build status in the build monitor (matt-edmondson)
- Implement dynamic column width management in build monitor table (matt-edmondson)

## v1.2.6 (patch)

Changes since v1.2.5:

- Refactor ClearData method to use expression-bodied member syntax (matt-edmondson)
- Add build updating indicator to the build monitor (matt-edmondson)
- Add Clear Data functionality to the build monitor (matt-edmondson)
- Add imgui.ini to .gitignore to exclude ImGui configuration files (matt-edmondson)
- Add branch filtering to build monitor and update related structures (matt-edmondson)

## v1.2.6-pre.3 (prerelease)

Changes since v1.2.6-pre.2:

- Bump the ktsu group with 1 update (dependabot[bot])

## v1.2.6-pre.2 (prerelease)

Changes since v1.2.6-pre.1:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync scripts\update-winget-manifests.ps1 (ktsu[bot])

## v1.2.6-pre.1 (prerelease)

Changes since v1.2.5:

- Sync global.json (ktsu[bot])
- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync .github\workflows\update-sdks.yml (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync .gitignore (ktsu[bot])
- Bump the ktsu group with 3 updates (dependabot[bot])
- Bump the microsoft group with 2 updates (dependabot[bot])
- Bump the ktsu group with 1 update (dependabot[bot])
- Bump Polyfill from 8.8.0 to 9.7.0 (dependabot[bot])
- Bump MSTest.Sdk from 3.10.2 to 4.0.2 (dependabot[bot])
- Bump the ktsu group with 4 updates (dependabot[bot])

## v1.2.5 (patch)

Changes since v1.2.4:

- Add handling for archived repositories in GitHub provider (matt-edmondson)

## v1.2.4 (patch)

Changes since v1.2.3:

- Refactor classes to use SemanticString for type safety and improve code clarity (matt-edmondson)
- Refactor project files to manage package versions centrally and update SDK references (matt-edmondson)
- Update README.md to clarify NuGetApiKey parameter as optional for publishing (matt-edmondson)
- Add GitHub Actions workflow to update ktsu SDKs weekly (matt-edmondson)
- Add CLAUDE.md for project guidance and architecture overview (matt-edmondson)
- Update .editorconfig, .gitignore, and .runsettings for improved settings and new files; modify PSBuild.psm1 for enhanced functionality and error handling. (matt-edmondson)
- Update ktsu.AppDataStorage package version to 1.15.5 (matt-edmondson)

## v1.2.4-pre.21 (prerelease)

Changes since v1.2.4-pre.20:

- Update: - ktsu.AppDataStorage to 1.15.6 - ktsu.Extensions to 1.5.6 - ktsu.TextFilter to 1.5.3 (dependabot[bot])

## v1.2.4-pre.20 (prerelease)

Changes since v1.2.4-pre.19:

- Update ktsu.AppDataStorage package version to 1.15.5 (matt-edmondson)

## v1.2.4-pre.19 (prerelease)

Changes since v1.2.4-pre.18:

- Update ktsu.AppDataStorage to 1.15.4 (dependabot[bot])

## v1.2.4-pre.18 (prerelease)

Changes since v1.2.4-pre.17:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync .editorconfig (ktsu[bot])
- Sync .gitattributes (ktsu[bot])
- Sync .gitignore (ktsu[bot])
- Sync .mailmap (ktsu[bot])
- Sync .runsettings (ktsu[bot])

## v1.2.4-pre.17 (prerelease)

Changes since v1.2.4-pre.16:

- Update ktsu.Extensions to 1.5.5 (dependabot[bot])

## v1.2.4-pre.16 (prerelease)

Changes since v1.2.4-pre.15:

- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync .editorconfig (ktsu[bot])
- Sync .gitattributes (ktsu[bot])
- Sync .gitignore (ktsu[bot])
- Sync .mailmap (ktsu[bot])
- Sync .runsettings (ktsu[bot])

## v1.2.4-pre.15 (prerelease)

No significant changes detected since v1.2.4-pre.14.

## v1.2.4-pre.14 (prerelease)

No significant changes detected since v1.2.4-pre.13.

## v1.2.4-pre.13 (prerelease)

No significant changes detected since v1.2.4-pre.12.

## v1.2.4-pre.12 (prerelease)

No significant changes detected since v1.2.4-pre.11.

## v1.2.4-pre.11 (prerelease)

No significant changes detected since v1.2.4-pre.10.

## v1.2.4-pre.10 (prerelease)

No significant changes detected since v1.2.4-pre.9.

## v1.2.4-pre.9 (prerelease)

No significant changes detected since v1.2.4-pre.8.

## v1.2.4-pre.8 (prerelease)

No significant changes detected since v1.2.4-pre.7.

## v1.2.4-pre.7 (prerelease)

No significant changes detected since v1.2.4-pre.6.

## v1.2.4-pre.6 (prerelease)

No significant changes detected since v1.2.4-pre.5.

## v1.2.4-pre.5 (prerelease)

No significant changes detected since v1.2.4-pre.4.

## v1.2.4-pre.4 (prerelease)

No significant changes detected since v1.2.4-pre.3.

## v1.2.4-pre.3 (prerelease)

Changes since v1.2.4-pre.2:

- Update: - ktsu.Extensions to 1.5.3 - ktsu.ImGuiPopups to 1.3.2 - ktsu.TextFilter to 1.5.2 (dependabot[bot])

## v1.2.4-pre.2 (prerelease)

No significant changes detected since v1.2.4-pre.1.

## v1.2.4-pre.1 (prerelease)

Changes since v1.2.3:

- Sync scripts\PSBuild.psm1 (ktsu[bot])

## v1.2.3 (patch)

Changes since v1.2.2:

- Remove Directory.Build.props and Directory.Build.targets files; add copyright notices to BuildMonitor source files. (matt-edmondson)
- Update DESCRIPTION.md to clarify application purpose and modify BuildMonitor.csproj to use ktsu.Sdk.App/1.8.0 (matt-edmondson)

## v1.2.3-pre.4 (prerelease)

Changes since v1.2.3-pre.3:

- Bump the ktsu group with 3 updates (dependabot[bot])

## v1.2.3-pre.3 (prerelease)

Changes since v1.2.3-pre.2:

- Bump the ktsu group with 2 updates (dependabot[bot])

## v1.2.3-pre.2 (prerelease)

Changes since v1.2.3-pre.1:

- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync .editorconfig (ktsu[bot])
- Sync .runsettings (ktsu[bot])

## v1.2.3-pre.1 (prerelease)

Changes since v1.2.2:

- Bump ktsu.Extensions from 1.5.1 to 1.5.2 in the ktsu group (dependabot[bot])

## v1.2.2 (patch)

Changes since v1.2.1:

- Update README to match standard template format (matt-edmondson)

## v1.2.2-pre.4 (prerelease)

Changes since v1.2.2-pre.3:

- Bump Microsoft.DotNet.ILCompiler in the microsoft group (dependabot[bot])

## v1.2.2-pre.3 (prerelease)

Changes since v1.2.2-pre.2:

- Bump the ktsu group with 2 updates (dependabot[bot])

## v1.2.2-pre.2 (prerelease)

Changes since v1.2.2-pre.1:

- Sync .editorconfig (ktsu[bot])

## v1.2.2-pre.1 (prerelease)

Changes since v1.2.1:

- Bump the ktsu group with 5 updates (dependabot[bot])

## v1.2.1 (patch)

Changes since v1.2.0:

- Update packages (matt-edmondson)

## v1.2.0 (minor)

Changes since v1.1.0:

- Add LICENSE template (matt-edmondson)
- Update packages (matt-edmondson)

## v1.1.1 (patch)

Changes since v1.1.0:

- Update packages (matt-edmondson)

## v1.1.0 (minor)

Changes since v1.0.0:

- [minor] Fix changelog tag reading in the case where there is only 1 tag present (matt-edmondson)
- [minor] Update packages and fix versioning script (matt-edmondson)

## v1.0.0 (major)

- Update make-version.ps1 (matt-edmondson)
- Update make-version.ps1 (matt-edmondson)
- Apply new editorconfig (matt-edmondson)
- Add build filtering and improve async handling (matt-edmondson)
- Add automation scripts for metadata and version management (matt-edmondson)
- Renamed metadata files (matt-edmondson)
- Rename LICENSE to LICENSE.md and update copyright information; remove obsolete RELEASES, azure-pipelines.yml, global.json, and setup.nsi files (matt-edmondson)
- Bump ktsu.AppDataStorage, ImGuiApp, ImGuiPopups, and ImGuiWidgets package versions (matt-edmondson)
- Bump ktsu.Extensions, ImGuiPopups, and ImGuiWidgets package versions (matt-edmondson)
- Bump ktsu package versions and add ILCompiler and ILLink.Tasks (matt-edmondson)
- Dont include cancelled builds in calcs (matt-edmondson)
- Update l;braries (matt-edmondson)
- Migrate ktsu.io to ktsu namespace (matt-edmondson)
- Update RELEASES (matt-edmondson)
- Include vcredist in the installer (matt-edmondson)
- Update RELEASES (matt-edmondson)
- Update setup.nsi (matt-edmondson)
- Add vcredist to installer for the native dependencies (matt-edmondson)
- Update build scripts (matt-edmondson)
- Fix an issue where you could not add new repo owners (matt-edmondson)
- Delete .gitmodules (matt-edmondson)
- Update RELEASES (matt-edmondson)
- Update RELEASES (matt-edmondson)
- Update setup.nsi (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update RELEASES (matt-edmondson)
- Change namespace to ktsu from ktsu.io (matt-edmondson)
- Update RELEASES (matt-edmondson)
- Update Directory.Build.props (matt-edmondson)
- Update Directory.Build.props (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update global.json (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml (matt-edmondson)
- Create global.json (matt-edmondson)
- Update azure-pipelines.yml (matt-edmondson)
- Update azure-pipelines.yml (matt-edmondson)
- chore: Update githubReleaseAsset path in azure-pipelines.yml (matt-edmondson)
- Update azure-pipelines.yml (matt-edmondson)
- Update azure-pipelines.yml (matt-edmondson)
- Update azure-pipelines.yml (matt-edmondson)
- Delete RELEASE file (matt-edmondson)
- Update setup.nsi (matt-edmondson)
- Update RELEASE (matt-edmondson)
- Update setup.nsi (matt-edmondson)
- Update RELEASE from  to 1.0.0-alpha.1 (Azure Pipeline)
- Update RELEASE (matt-edmondson)
- Update setup.nsi (matt-edmondson)
- Update RELEASE from  to 1.0.0-alpha.1 (Azure Pipeline)
- Add script for installing dotnet 8 during installation (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update RELEASE from  to 1.0.0-alpha.1 (Azure Pipeline)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- new file:   RELEASE (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Sync main (#5) (matt-edmondson)
- Delete .github/workflows/dotnet-application.yml (matt-edmondson)
- Add Azure DevOps build scripts (#4) (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Remove unneeded humanizer packages (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix build script (matt-edmondson)
- Fix name/displayName in build script (matt-edmondson)
- Fix indenting on build script (matt-edmondson)
- Add mailmap file (matt-edmondson)
- Add nsis installer script (matt-edmondson)
- Merge branch 'dev' of https://github.com/ktsu-io/BuildMonitor into dev (matt-edmondson)
- Improve status tracking of async requests (#3) (matt-edmondson)
- Sync main (#2) (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Update azure-pipelines.yml for Azure Pipelines (matt-edmondson)
- Set up CI with Azure Pipelines (matt-edmondson)
- update application build script (matt-edmondson)
- Update build script (matt-edmondson)
- Application build script (matt-edmondson)
- Improve status tracking of async requests (matt-edmondson)
- Refactor to use concurrent dictionaries instead of manual locks (matt-edmondson)
- Improve debug output (matt-edmondson)
- Use pagination on the runs sync (matt-edmondson)
- Fix syncing (matt-edmondson)
- Use sequential syncs to avoid being rate limited (matt-edmondson)
- Add some thread sychronization (matt-edmondson)
- Time formatting (matt-edmondson)
- Give duration its own dedicated column (matt-edmondson)
- Update progress in realtime (matt-edmondson)
- Add project files. (matt-edmondson)

