# MTS site map (for the MTS tooling)

Read-only scan of modthesims.info on 2026-10-29 from the maintainer's logged-in Chrome (Claude in Chrome, GET requests only, nothing submitted). Use: build the MTS helper (Chrome extension in the maintainer's own browser, PLAN.md "MTS tooling"). Rules: reads on demand, human pacing, every post/upload/message is sent by the maintainer or after his explicit OK for that exact text.

The site is vBulletin 3.x (forms carry a session `securitytoken`; never log or store it). The upload wizard is a separate app on `wizard.modthesims.info`.

## Upload (wizard.modthesims.info, "Upload Sorceror")

Steps in the page: Welcome, Upload & Compatibility, Guidelines, Images, Description, Additional Information, Preview, Bypass Check, Submit, Done. Drafts can be exported/imported as JSON (`exportData` / `importData`, "Save/Load") and live in browser local storage.

| Endpoint | Use |
|---|---|
| `/api/uploadfile.php` | file and image upload (Dropzone) |
| `/api/deletefile.php` | remove an uploaded file |
| `/api/updateorder.php` | image order |
| `/api/imageslots.php?f=<forum>` | image slots for the category |
| `/api/updatedescription.php` | save the description |
| `/helpers/parsebbcode.php` | BBCode preview |
| `/api/forumlist.php?g=<game>` | categories per game |
| `/api/epicons.php?game=<game>` | pack (EP/SP) icons for "Packs Required" |
| `/api/searchparms.php?f=<forum>` | search parameters / tags per category |
| `/api/getrubrics.php?r=<id>` | guideline text |
| `/api/usercredit.php?f=` | credits lookup |
| `/ajax/zipinfo.php?aid=<file id>` | archive contents check |
| `/submitupload.php` | final submit to the moderation queue |

Form fields seen: `description`, `keywordsPaste` / `keywordinput`, CC credit lists (`included_*`, `required_*`, `mesh_*`, bulk paste), `relateduploadtext`, `multiposttext`, `custominstalltext`, `agreement`. Guidelines: modthesims.info/rubrics/ (bypass info rubric 4175; CC credit guides 4171-4173).

Plan for us: generate the wizard's export JSON from our release data (title, description BBCode, packs required, tags, credits), import it with the wizard's own "Load", attach the files by hand or through the Dropzone, the maintainer checks the preview and presses Submit.

## Comments on a download

Download pages are `/d/<id>/<slug>.html`. The comment box is the "Thanks" box: textarea `thankscomment` (length check `checkThanksLength`, also a thanks-only button `thankDownloadOnly`), sent through the site's ajax script. Each download has a discussion thread (`/showthread.php?t=<thread>`); replies go through vBulletin `newreply.php`. Report a post: `/report.php?p=<post>`. Favourites `/favourites.php`. Exact POST of a comment: capture once with the network panel when the maintainer posts the first one.

## Search

- Forums/posts: `POST /search.php` with `do=process`, `query`, `titleonly`, `searchuser`, `starteronly`, `exactname`, `replyless`, `replylimit`, `searchdate`, `beforeafter`, `sortby`, `order`, `showposts`, `forumchoice[]`, `childforums`.
- Downloads: `GET /downloads.php` with `tag`, `showType`, `f` (category), `gs` (game filters).
- Members: `GET /getmember.php?member=<name>`; profile `/member.php?u=<id>`.

## Messages and staff

- Private message: `POST /private.php` with `do=insertpm`, `recipients`, `title`, `message` (+ `receipt`, `savecopy`, `parseurl`); inbox `GET /private.php`, compose form `/private.php?do=newpm`.
- Contact the site team: `POST /sendmessage.php` with `do=docontactus`, `name`, `email`, `subject` (choice) / `other_subject`, `message`.
- Staff list: `/showgroups.php`. Creator issues forum `/fd.php?f=492`, creator feedback `/f/473/`, site issues `/f/24/`; wizard help: MTS Discord `#wizard-discussion`.
- Rules `/t/517758`, FAQ `/t/517769`.

## Helper

Built on this map: `tools/mts-helper/` (Chrome extension in the maintainer's own profile + CLI `node tools/mts-helper/cli/mts.ts`): whoami, download and forum search, download stats and comments, own uploads, inbox and PM read, form drafts (comment, reply, PM, contact) that are filled but never sent, and upload-wizard drafts loaded through the wizard's own import. Install, rules and the first live check: `tools/mts-helper/README.md`.

Confirmed while building it (2026-10-29, read-only): guests see the navbar login form (`vb_login_username`); downloads search = `downloads.php?showType=1&gs=<bits>&p=<page>&tag=<text>` (gs: 1 Sims 2, 2 Sims 3, 4 Sims 4), cards `smol-card-component`; a creator's uploads `/downloads/all/?u=<member>`; download stats in `#statistics_bar`; comments in `showthread.php?t=<id>&chat=1` (`article#post<id>`, thread id = download id); guest forum search answers 401; the wizard needs login, its import (`#importData` textarea + `importData()`) reads title, description, keywords, CC credit rows `{what, by, at, imadethis}`, `games` (pack ids from `/api/epicons.php?game=TS3`) and the session fields `posthash` / `poststarttime`.
