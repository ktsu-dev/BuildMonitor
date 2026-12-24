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

