// MTS helper: every page selector and HTML parser in one place (content script, isolated world; also imported by
// cli/mts.ts --self-check, which runs each parser against a fixture). Parsers take page HTML text and return plain
// data; they never read cookies, the securitytoken or form hidden fields.
// Status per parser: [verified] = checked against the live page markup on 2026-10-29 (guest view);
// TODO(live) = written from vBulletin 3 defaults, needs one look at the logged-in page (README "First live check").

const decode = (s: string) => s
  .replace(/&nbsp;/g, ' ').replace(/&raquo;/g, '»').replace(/&ndash;/g, '–').replace(/&hellip;/g, '…')
  .replace(/&#(\d+);/g, (_, n) => String.fromCodePoint(Number(n)))
  .replace(/&#x([0-9a-f]+);/gi, (_, n) => String.fromCodePoint(parseInt(n, 16)))
  .replace(/&quot;/g, '"').replace(/&#39;|&apos;/g, "'").replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&amp;/g, '&');

/** HTML fragment -> readable text: line breaks kept, tags dropped, entities decoded. */
const text = (h: string) => decode(h.replace(/<(script|style)[\s\S]*?<\/\1>/gi, '').replace(/<br\s*\/?>/gi, '\n')
  .replace(/<\/(p|div|li|blockquote|tr)>/gi, '\n').replace(/<[^>]*>/g, ''))
  .split('\n').map((l) => l.replace(/[ \t ]+/g, ' ').trim()).join('\n').replace(/\n{3,}/g, '\n\n').trim();

/** "38,231" -> 38231, "1.1k" -> 1100, "2.3m" -> 2300000; null when absent. */
const num = (s: string | undefined) => {
  if (!s) return null;
  const m = /([\d.,]+)\s*([km])?/i.exec(s.trim());
  if (!m) return null;
  const v = Number(m[1].replace(/,/g, ''));
  return Math.round(v * (m[2] ? (m[2].toLowerCase() === 'k' ? 1e3 : 1e6) : 1));
};
const first = (re: RegExp, s: string) => re.exec(s)?.[1];

const mtsSel = {
  text, num,

  /** Form fields the draft commands fill (never submitted by the helper). */
  FORM: {
    comment: 'textarea[name="thankscomment"]',   // download page Thanks box [verified: site map]
    reply: 'textarea[name="message"]',           // newreply.php, vB3 plain editor; TODO(live): WYSIWYG mode hides it
    pmTo: '[name="recipients"]',                 // private.php?do=newpm [site map]
    pmTitle: '[name="title"]',
    pmMessage: 'textarea[name="message"]',
    contactSubject: '[name="subject"]',          // sendmessage.php [site map]; select or text: TODO(live)
    contactOther: '[name="other_subject"]',
    contactMessage: 'textarea[name="message"]',
  },

  /** Logged in = no navbar login form [verified for the guest side: input vb_login_username]. */
  loggedIn: (html: string) => !/name="vb_login_username"/.test(html),

  /** Own member name and id. TODO(live): assumes the user menu links the own profile (/m/<id>) before the logout link. */
  selfUser(html: string): { id: string; name: string } | null {
    const i = html.search(/login\.php\?do=logout/);
    if (i < 0) return null;
    // live navbar (2026-10-29): user menu "My Profile" -> /member.php?u=<id>, then Edit Profile ... Logout
    const ms = [...html.slice(Math.max(0, i - 4000), i).matchAll(/href="(?:https:\/\/modthesims\.info)?\/(?:m\/|member\.php\?u=)(\d+)\/?"[^>]*>([^<]+)</g)];
    const m = ms.at(-1);
    if (!m) return null;
    const text = decode(m[2]).trim();
    // the menu link says "My Profile"; the name then comes from the navbar greeting when the page has one
    const name = /^my profile$/i.test(text) ? decode(/Welcome,?\s*(?:<[^>]+>)*\s*([^<!,]+)/i.exec(html)?.[1] ?? '').trim() : text;
    return { id: m[1], name };
  },

  /** Download cards on downloads.php / /downloads/... listings [verified: smol-card-component markup]. */
  cards(html: string) {
    return html.split(/class="smol-card-component"/).slice(1).map((c) => {
      // the server writes href='...'; the rendered DOM the job reads (outerHTML) re-serializes it as href="..."
      const link = /href=["']\/d\/(\d+)\/([^"']+?)\.html["']/.exec(c);
      if (!link) return null;
      return {
        id: link[1],
        url: `https://modthesims.info/d/${link[1]}/${link[2]}.html`,
        title: text(first(/class="downloadtitle[^"]*">[\s\S]*?<a [^>]*>([\s\S]*?)<\/a>/, c) ?? ''),
        creator: text(first(/class="downloadcreatorname">[\s\S]*?<a [^>]*>([\s\S]*?)<\/a>/, c) ?? ''),
        date: text(first(/class="downloadcreatorname">[\s\S]*?<\/span>([\s\S]*?)(?:<!--|<\/p>)/, c) ?? ''),
        game: first(/class="[^"]*epicon"[^>]*title="([^"]*)"/, c) ?? null,
        comments: num(first(/title="Comments"><\/i>\s*([\d.,]+[km]?)/i, c)),
        views: num(first(/title="Views"><\/i>\s*([\d.,]+[km]?)/i, c)),
        favourited: num(first(/title="Favourited"><\/i>\s*([\d.,]+[km]?)/i, c)),
        category: text(first(/class="forumtitles">([\s\S]*?)<\/p>/, c) ?? '').replace(/\s*»\s*/g, ' > '),
      };
    }).filter((x) => x !== null);
  },

  /** Download page: title and statistics bar [verified], comment thread id from the comments iframe [verified]. */
  download(html: string) {
    return {
      title: text(first(/id="scroll_title"[\s\S]*?<h1>([\s\S]*?)<\/h1>/, html) ?? ''),
      downloads: num(first(/Downloaded\s*<span class="bold">([\d,]+)<\/span>/, html)),
      thanks: num(first(/id="numthanksf"[^>]*>([\d,]+)</, html)),
      favourited: num(first(/<span class="bold">([\d,]+)<\/span>\s*Favourited/, html)),
      views: num(first(/<span class="bold">([\d,]+)<\/span>\s*Views/, html)),
      threadId: first(/showthread\.php\?t=(\d+)&(?:amp;)?chat=1/, html) ?? null,
    };
  },

  /** Download page file list: getfile links on modthesims.info / chii.modthesims.info, name = link text.
   *  TODO(live): written from the getfile.php?file=<id> link form; check the file table once logged in. */
  getfiles(html: string) {
    const seen = new Set<string>();
    const out: { file: string; name: string; url: string }[] = [];
    for (const m of html.matchAll(/href=["']((?:https:\/\/(?:chii\.)?modthesims\.info)?\/getfile\.php\?file=(\d+)[^"']*)["'][^>]*>([\s\S]*?)<\/a>/g)) {
      const name = text(m[3]).replace(/\s+/g, ' ').trim();
      if (!name || seen.has(m[2])) continue;
      seen.add(m[2]);
      const url = decode(m[1]);
      out.push({ file: m[2], name, url: url.startsWith('/') ? `https://modthesims.info${url}` : url });
    }
    return out;
  },

  /** Comments in the download's chat view (showthread.php?t=<id>&chat=1) [verified page 1]. The page parameter
   *  (&page=N) and the page links are vBulletin defaults: TODO(live) on a download with more than one page. */
  comments(html: string) {
    const items = html.split(/<article id="post(?=\d)/).slice(1).map((a) => {
      const body = a.split(/<div class="columns chat-message-footer|<\/article>/)[0];
      return {
        postId: first(/^(\d+)/, a) ?? '',
        author: text(first(/<a href="\/m\/\d+"[^>]*>([\s\S]*?)<\/a>/, a) ?? ''),
        date: text(first(/fa-clock"><\/i>\s*<span class="hidden-phone">([\s\S]*?)(?:&#8211;|–)/, a) ?? ''),
        text: text((first(/<div class="chat-message">([\s\S]*)$/, body) ?? '').replace(/<\/div>\s*$/, '')),
      };
    });
    const pages = Math.max(1, ...[...html.matchAll(/[?&](?:amp;)?page=(\d+)/g)].map((m) => Number(m[1])));
    return { total: num(first(/(\d[\d,]*) total comments/, html)), pages, items };
  },

  /** Forum search results (search.php?do=process, showposts=1). TODO(live): guest search needs login (401), so this
   *  takes every thread/post link after the result header and drops the navbar ones. */
  forumResults(html: string) {
    const start = html.search(/id="searchresults|Search Results|<!-- search results/i);
    const body = start < 0 ? html : html.slice(start);
    const seen = new Set<string>();
    const out: { kind: 'thread' | 'post'; id: string; title: string; url: string }[] = [];
    for (const m of body.matchAll(/href="(?:https:\/\/modthesims\.info)?\/?showthread\.php\?(?:[^"]*?&amp;)?([tp])=(\d+)[^"]*"[^>]*>([\s\S]*?)<\/a>/g)) {
      const title = text(m[3]);
      const key = m[1] + m[2];
      if (!title || seen.has(key)) continue;
      seen.add(key);
      out.push({ kind: m[1] === 't' ? 'thread' : 'post', id: m[2], title, url: `https://modthesims.info/showthread.php?${m[1]}=${m[2]}` });
    }
    return out;
  },

  /** PM folder list (private.php). TODO(live): vBulletin 3 pm_messagelistbit (title link do=showpm&pmid=, date in
   *  a float-right span, sender in the second smallfont div, pm_new status icon = unread). */
  inbox(html: string) {
    return html.split(/(?=<td[^>]*id="m\d+")/).slice(1).map((row) => {
      const id = first(/id="m(\d+)"/, row);
      const title = first(/do=showpm&(?:amp;)?pmid=\d+[^>]*>([\s\S]*?)<\/a>/, row);
      if (!id || title === undefined) return null;
      const at = html.indexOf(row), tr = html.lastIndexOf('<tr', at);
      const before = html.slice(tr < 0 ? Math.max(0, at - 600) : tr, at); // this row's status icon cell only
      const small = [...row.matchAll(/<div class="smallfont">([\s\S]*?)<\/div>/g)].map((m) => m[1]);
      const sender = small.at(-1) ?? '';
      return {
        id,
        title: text(title),
        sender: text(sender.replace(/<span[^>]*float:\s*right[^>]*>[\s\S]*?<\/span>/i, '')),
        date: text([...row.matchAll(/<span[^>]*float:\s*right[^>]*>([\s\S]*?)<\/span>/gi)].map((m) => m[1]).join(' ')),
        unread: /pm_new|pm_unread/i.test(before + row.slice(0, 300)),
      };
    }).filter((x) => x !== null);
  },

  /** One PM (private.php?do=showpm&pmid=<id>). TODO(live): vBulletin 3 postbit (bigusername, post_message_<id>). */
  pm(html: string) {
    return {
      title: text(first(/<div class="smallfont">\s*<strong>([\s\S]*?)<\/strong>/, html) ?? first(/<title>([\s\S]*?)<\/title>/, html) ?? ''),
      from: text(first(/class="bigusername"[^>]*>([\s\S]*?)<\/a>/, html) ?? first(/<a href="\/m\/\d+"[^>]*>([\s\S]*?)<\/a>/, html) ?? ''),
      date: text(first(/<a name="post\d+">[\s\S]*?<\/a>([\s\S]*?)<\/td>/, html) ?? ''),
      text: text(first(/<div id="post_message_\d+">([\s\S]*?)<\/div>\s*<!-- \/ message -->/, html) ?? first(/<div id="post_message_\d+">([\s\S]*?)<\/div>/, html) ?? ''),
    };
  },
};

(globalThis as unknown as { mtsSel: typeof mtsSel }).mtsSel = mtsSel;
