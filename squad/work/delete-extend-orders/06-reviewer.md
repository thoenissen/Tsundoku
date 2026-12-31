Role: reviewer
Commit: 8d8836e8d6b070433e8f3f21b20b924970a1c8ee
Verdict: #91: pass; #95: pass

## #91

### Scope

Delta against `055f6ee1e5c080013b1a3c0e963131d221f54aef` at head `8d8836e8d6b070433e8f3f21b20b924970a1c8ee`, base `origin/main` `3333e47c1141df7dce846a7ed6729bfd4212336c`. The delta is the merge `26ad88c` (#103). The full diff was reviewed in `05-reviewer.md` and was not reviewed again.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

### Previous findings

`05-reviewer.md` has no findings.

### Checked

- **Order items.** The numbers that #103 shows come from `Store.GetOrderItems()` and `Store.GetOrderItemsOfVolume()`. `CollectionStore` leaves out deleted entities, and the projection of `DeleteOrder` marks the items as deleted, so items of a deleted order are no longer counted before a volume, an edition or a series is deleted.
- **Texts.** "The orders stay, but without these items" (#103) agrees with `OrderDetail.DeleteQuestion`: one describes the deletion of a volume, the other the deletion of an order. An order that has lost all its items this way still offers its actions, because they do not depend on the items.
- **Concept.** #103 changed the rows `/series/{id}` and `/volumes/{id}`, this run 6.2, 7.1, 9 and the row `/orders/{id}`. All changes are present, and none contradicts another.

### Follow-up candidates

_None._

## #95

### Scope

As for #91.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

### Previous findings

`05-reviewer.md` has no findings.

### Checked

- #103 changes nothing that adding volumes uses: `Features/Orders`, `Features/Sync`, `VolumeTile` and `VolumeStatusIcon` are the same as at `055f6ee`.

### Follow-up candidates

_None._

## Whole run

### Merge

- `git show --remerge-diff 26ad88c` is empty: the merge contains no manual change.
- The added and removed lines under `src`, `tests` and `docs` are identical in `90cd091..055f6ee` and `origin/main..HEAD` (compared by checksum), so neither side lost a change.
- After the merge, only files in `squad/work/` changed.
- Both sides changed three files: `docs/concept.md` and the two resource files. Each resource file is valid XML and has 245 keys without duplicates, the same ones in `en` and `de`.

### Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 435 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: `0 Warning(s)`, `0 Error(s)`.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 862 passed (856 before, plus the 6 tests of #103), server 235 passed, 0 failed.
- `docker info` fails, so the integration tests did not run in their regular form. In an export of this head outside the repository, with `PostgreSqlFixture` pointed at a local PostgreSQL 16, `--filter "Category=Integration"` gave 196 passed and 10 failed of 206, as in `05-reviewer.md`. The 10 (9 in `ContainerImageTests`, 1 in `PostgreSqlContainerTests`) all fail with `Failed to connect to Docker endpoint`. CI has to run them, and all others against `postgres:19`.

### Layout check

Not repeated. The result in `05-reviewer.md` for `055f6ee` still holds, because no page this run changed is affected by the merge:

- `Features/Orders`, `Components`, `Layout` and `wwwroot` (with `app.css`) of the client have no difference between `055f6ee` and this head, nor do `VolumeTile` and `VolumeStatusIcon`, which the order pages also use.
- In the resources, the merge only adds `VolumeDetail.DeleteOrderItems`, which only the confirmations for deleting a volume, an edition and a series use.
- In the other direction, the only style rule of this run, `.order-actions`, is used only by `OrderDetailPage`, so it does not reach the confirmations of #103. Their layout was not looked at here; it belongs to #103.

### Follow-up candidates

_None._ The labels of the bottom navigation are recorded as #104.
