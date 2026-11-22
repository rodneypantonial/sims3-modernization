# MTS helper

A Chrome extension plus a command line for working with ModTheSims (modthesims.info) from this repo: check the login, search downloads and forums, read a download's stats and comments, list your own uploads, read your private messages, download a mod's files into your Downloads folder (one file at a time, slowly), list the Most Downloaded game mods, and prepare (never send) comments, replies, PMs, contact messages and upload-wizard drafts. Site map: `docs/mts-site-map.md`.

## Rules (enforced in code)

- **Your own browser only.** Jobs run in your own logged-in Chrome profile. The helper never logs in, never stores or logs passwords, cookies or `securitytoken` values, and has no `cookies` permission.
- **Talks to three places only:** `modthesims.info`, `wizard.modthesims.info` (content scripts, in the tab) and the CLI on `127.0.0.1`. The service worker and the poller talk to `127.0.0.1` only. The one exception: `download-files` has the worker start Chrome's own download (the `downloads` permission) of a `getfile.php?file=<n>` link on `modthesims.info` or `chii.modthesims.info`, only for a live `download-files` job, never with a save prompt, into `Downloads/mts-compat/<download id>/` (`build.ts --self-check` checks that this is the only download call and that the checks stay in front of it).
- **Reads on demand, human pacing.** Nothing polls the site in the background. A job starts only when you run a command; one job at a time (lock file with the PID; a lock left by a killed run is stale once its PID is dead), at least ~3 s between site requests (plus jitter), at most 5 comment pages per command; files at least 30 s apart, list items at least 60 s apart, stop at the first error.
- **Writes are never sent automatically.** Draft commands open the site's own form in a visible tab, fill it, outline the filled fields and stop. You read it and press the site's button yourself. The CLI has no send command, and the content scripts contain no submit, click or POST (checked by `node tools/mts-helper/build.ts --self-check`).

The extension's local poller asks `127.0.0.1:47831` once a second for a job offer from the CLI. That is a local connection, never a request to MTS.

## Install (once, in your own Chrome profile)

1. `node tools/mts-helper/build.ts` (writes `tools/mts-helper/build/ext/`, git-ignored; rerun after every pull that changes `ext/`).
2. Chrome > Extensions (`chrome://extensions`) > turn on **Developer mode** > **Load unpacked** > choose `<repo>/tools/mts-helper/build/ext`.
3. After a rebuild, press the reload arrow on the extension's card.
4. The CLI finds the profile itself: the one with this extension loaded, most recently used first. To force one, use `--profile <dir>` or `MTS_CHROME_PROFILE` (`Profile 1`, ...; see `chrome://version`, "Profile Path").

The first command pairs the extension with the CLI: it opens the extension's options page with a key (the tab closes itself) and then the job. Later jobs open without focusing Chrome.

## Commands

All print one JSON object (`ok`, `cmd`, data or `error`). Exit 0 ok, 1 error, 3 no result in time (Chrome, extension or login needs you).

```
node tools/mts-helper/cli/mts.ts whoami [--name]                     # logged in yes/no; --name adds your user name
node tools/mts-helper/cli/mts.ts search downloads --query <text> [--game ts2|ts3|ts4] [--page n]   # --tag works as --query: the site searches by tag text
node tools/mts-helper/cli/mts.ts search forums [--query <text>] [--user <name>]
node tools/mts-helper/cli/mts.ts download <url|id> [--page n] [--pages n]   # title, downloads, thanks, favourites, views, comments
node tools/mts-helper/cli/mts.ts my-uploads [--page n]
node tools/mts-helper/cli/mts.ts inbox [--page n]
node tools/mts-helper/cli/mts.ts pm <id>                             # opening a PM marks it read on the site
node tools/mts-helper/cli/mts.ts draft comment <download url|id> --file text.txt
node tools/mts-helper/cli/mts.ts draft reply <thread or post url|thread id> --file text.txt
node tools/mts-helper/cli/mts.ts draft pm --to <name> --title <title> --file text.txt
node tools/mts-helper/cli/mts.ts draft contact --subject <subject> --file text.txt
node tools/mts-helper/cli/mts.ts upload-draft --from listing.json [--print]
node tools/mts-helper/cli/mts.ts download-files <url|id> [--only <name part>,...]   # the page's files -> Downloads/mts-compat/<id>/
node tools/mts-helper/cli/mts.ts top-mods [--game ts3] [--category gamemods] [--page start] [--pages n<=20] [--out list.json]   # Most Downloaded, 1 page per job, rank from the page
node tools/mts-helper/cli/mts.ts download-list --from list.json [--only ...]     # download-files per item, resumable
```

`download-files` skips names already in the item's folder and reports `files` (name, saved path under `mts-compat/`, bytes), `skipped`, `listed`. `download-list` takes `top-mods` output (or any `[id|url|{id}]` list), waits >= 60 s between items, writes `.mts-files.json` into each finished item's folder and skips those on a rerun, so a stopped list resumes where it stopped. `--downloads <dir>` if Chrome saves somewhere other than `~/Downloads`. Files land outside the repo; copy what the compatibility scan needs into `game-copy/compat-mods/` yourself.

**After pulling the download commands:** rebuild (`node tools/mts-helper/build.ts`) and press the extension's reload arrow once; Chrome may show the new "Manage your downloads" permission. Not checked live yet (TODO(live)): the getfile link markup on a logged-in download page (`sel.ts getfiles`) and the Most Downloaded cards (`/downloads/ts3/414/page/<n>/?csort=7`, same card markup as search).

Options: `--profile <dir>`, `--timeout <s>`. Member ids are never printed.

### Upload drafts

`upload-draft` reads a listing file (`listing.example.json`: `game`, `title`, `description` or `descriptionFile` (BBCode), `packs` (names as the wizard lists them, or pack ids), `keywords`, `credits.required/included/meshes` as `{ what, by, url }`, optional `relatedUploads`, `customInstall`, `multipost`), opens the upload wizard and loads it through the wizard's own Save/Load import (`importData()`, the "Import Data" button's function). Values the listing does not set (session `posthash`, files already attached, category) are kept from the open wizard. Unknown pack names are reported in `unknownPacks`. `--print` shows what would be loaded without opening Chrome. Then attach the files in that tab, check every step and the preview, and press Submit yourself. The import switches the wizard to its "edit" mode, as its own Load does.

## First live check

Parsers live in one file, `ext/src/sel.ts`; each has a fixture in `cli/mts.ts --self-check`. Checked against the live (guest) pages on 2026-10-29: download search cards, download page title and stats, comments page 1, the login form, and the wizard's import format. Marked `TODO(live)`, to check once with the extension loaded and you logged in, in this order:

1. `whoami --name` (own user link `selfUser`), then `my-uploads` (uses `/downloads/all/?u=<own id>`).
2. `inbox`, `pm <id>` (vBulletin 3 defaults).
3. `search forums --query test` (results markup; guests get 401).
4. `download <id> --pages 2` on a download with over one page of comments (`&page=N`).
5. `draft reply`, `draft pm`, `draft contact` (field names from the site map; WYSIWYG editor mode or a subject select may need a selector change); `draft comment` (`thankscomment`).
6. `upload-draft --from tools/mts-helper/listing.example.json` on the wizard, then discard the draft there.

If a parser returns nothing, save the page (Ctrl+S) outside the repo, fix the selector in `sel.ts`, add a small made-up fixture to `cli/mts.ts`, rebuild and reload the extension.

## Design and security

Copied from the TI helper extension's pattern:

- **Job offer:** the CLI listens once on `127.0.0.1:47831` (`POST /job`), answers only the MTS helper's own `chrome-extension://<id>` origin with Host `127.0.0.1:47831`, and signs the offer (HMAC-SHA256 over `<ts>\n<active>\n<url>`) with a key stored in `~/.config/sims3-mts-helper/ext-key` and paired to the extension through its options page (web pages cannot open extension pages). The worker checks signature, age (60 s), replay, `https` and the MTS hosts before it opens the tab. Not picked up in 4 s: the CLI launches Chrome with the pairing page and the job URL.
- **Job gate:** the tab URL carries `?mts-cb=<port>.<token>` (random port, random 128-bit token, removed from the address bar at once). The content script asks the worker, the worker asks `GET 127.0.0.1:<port>/<token>`; only the CLI that opened the tab answers, and its answer is the job itself, so the job never travels in the URL. A link from anywhere else has no live token and runs nothing.
- **Result:** `POST 127.0.0.1:<port>/<token>` with the JSON; the server closes after it. Only the MTS content scripts can send it (sender tab host checked). Read-job tabs the worker opened are closed afterwards; draft tabs stay open for you.

Files: `ext/manifest.json`, `ext/src/` (`bg.ts` worker, `poll.ts` local poller, `job.ts` job runner, `sel.ts` selectors and parsers, `wizard-main.ts` wizard import in the page world, `options.ts` pairing), `build.ts`, `cli/mts.ts`, `cli/handoff.ts`, `cli/chrome.ts`. Port 47831 and the `mts-*` names differ from the TI helper's, so both extensions can be loaded side by side.
