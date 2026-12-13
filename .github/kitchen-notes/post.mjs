// Posts one ChefBot Kitchen Notes entry from posts.json to Bluesky.
// Run by .github/workflows/kitchen-notes.yml.
//
// With no NOTE it posts the earliest note dated today or before (UTC) that the account hasn't posted yet, one per
// run, so a run GitHub skipped or a failed login only delays a note by a day instead of losing it.
//
// NOTE           post this note number now, whatever its date
// DRY_RUN=true   print the post and check it, but don't post (it still reads the account's posts if it can log in)
// QUOTE_POST_URL bsky.app link to the intro post that note #1 quotes (optional)
// BLUESKY_HANDLE, BLUESKY_APP_PASSWORD, BLUESKY_SERVICE (default https://bsky.social)

import { readFile } from 'node:fs/promises';
import { AtpAgent, RichText } from '@atproto/api';

const here = new URL('.', import.meta.url);
const repoRoot = new URL('../../', import.meta.url);
const maxGraphemes = 300;
const maxImageBytes = 1_000_000;
// Image names in commands (`ghcr.io/freereins/chef-bot`) look like links to Bluesky but lead nowhere useful.
const notLinks = ['https://ghcr.io/'];

const env = process.env;
const dryRun = env.DRY_RUN === 'true';
const note = (env.NOTE ?? '').trim();
const hasLogin = Boolean(env.BLUESKY_HANDLE && env.BLUESKY_APP_PASSWORD);

const posts = JSON.parse(await readFile(new URL('posts.json', here), 'utf8'));
const agent = new AtpAgent({ service: env.BLUESKY_SERVICE || 'https://bsky.social' });

if (!hasLogin && !dryRun) {
  fail('BLUESKY_HANDLE and BLUESKY_APP_PASSWORD must be set as repository secrets.');
}
if (hasLogin) {
  await agent.login({ identifier: env.BLUESKY_HANDLE, password: env.BLUESKY_APP_PASSWORD });
}
const posted = hasLogin ? await postedNotes(agent) : null;

const post = pickPost();
if (!post) process.exit(0);

const image = await readFile(new URL(post.img, repoRoot));
const size = pngSize(image);
if (image.length > maxImageBytes) {
  fail(`${post.img} is ${image.length} bytes; Bluesky takes images up to ${maxImageBytes}. Shrink it and run again.`);
}

const rt = new RichText({ text: post.text });
if (rt.graphemeLength > maxGraphemes) {
  fail(`Note #${post.n} is ${rt.graphemeLength} characters; Bluesky takes up to ${maxGraphemes}. Shorten it in posts.json.`);
}
if (hasLogin) await rt.detectFacets(agent);
else rt.detectFacetsWithoutResolution();
rt.facets = rt.facets?.filter(f => !f.features.some(x => notLinks.some(prefix => x.uri?.startsWith(prefix))));

console.log(`Note #${post.n} (${post.date}), ${rt.graphemeLength} characters, image ${post.img} ${size.width}x${size.height}`);
console.log('---');
console.log(post.text);
console.log('---');
console.log(`Alt text: ${post.alt}`);
console.log(`Links and tags: ${describeFacets(rt)}`);
if (post.n === 1) console.log(`Quotes: ${env.QUOTE_POST_URL || '(nothing, KITCHEN_NOTES_INTRO_POST is not set)'}`);

if (dryRun) {
  console.log('Dry run: nothing was posted.');
  process.exit(0);
}

const uploaded = await agent.uploadBlob(image, { encoding: 'image/png' });
const images = {
  $type: 'app.bsky.embed.images',
  images: [{ image: uploaded.data.blob, alt: post.alt, aspectRatio: size }],
};

let embed = images;
if (post.n === 1 && env.QUOTE_POST_URL) {
  const quoted = await resolvePost(agent, env.QUOTE_POST_URL);
  embed = {
    $type: 'app.bsky.embed.recordWithMedia',
    record: { $type: 'app.bsky.embed.record', record: quoted },
    media: images,
  };
}

const created = await agent.post({
  text: rt.text,
  facets: rt.facets,
  embed,
  langs: ['en'],
  createdAt: new Date().toISOString(),
});
console.log(`Posted note #${post.n}: ${webUrl(created.uri)}`);

function pickPost() {
  if (note) {
    const found = posts.find(p => String(p.n) === note);
    if (!found) fail(`There is no note #${note} in posts.json. Pick a number from 1 to ${posts.length}.`);
    if (posted?.has(found.n)) {
      console.log(`Note #${found.n} is already posted (${posted.get(found.n)}). Nothing to do.`);
      return null;
    }
    return found;
  }

  const due = posts.filter(p => p.date <= today()).sort((a, b) => a.date.localeCompare(b.date) || a.n - b.n);
  if (!posted) {
    // A dry run without the secrets can't see what's posted: show the newest note that is due.
    const latest = due.at(-1);
    if (!latest) console.log(`No Kitchen Notes post is due by ${today()}. Nothing to do.`);
    else console.log(`Without the secrets this can't check what's already posted; showing the newest note due.`);
    return latest ?? null;
  }

  const waiting = due.filter(p => !posted.has(p.n));
  if (waiting.length === 0) {
    console.log(`Every note due by ${today()} is posted. Nothing to do.`);
    return null;
  }
  const late = waiting.filter(p => p.date < today());
  if (late.length > 0) {
    const list = late.map(p => `#${p.n} (${p.date})`).join(', ');
    console.log(`::warning::Behind schedule: ${list} not posted yet. They post one per run, oldest first.`);
  }
  return waiting[0];
}

function firstLine(text) {
  return text.split('\n', 1)[0].trim();
}

function today() {
  return new Date().toISOString().slice(0, 10);
}

// Notes the account has already posted, each with its link: a recent post of its own that starts with the note's
// first line counts, so a re-run never posts twice even though the posts carry no series number.
async function postedNotes(atp) {
  const openers = posts.map(p => [p.n, firstLine(p.text)]);
  const found = new Map();
  let cursor;
  for (let page = 0; page < 5; page++) {
    const res = await atp.getAuthorFeed({ actor: atp.session.did, filter: 'posts_no_replies', limit: 100, cursor });
    for (const item of res.data.feed) {
      if (item.post.author.did !== atp.session.did) continue;
      const opener = firstLine(item.post.record.text ?? '');
      for (const [n, line] of openers) {
        if (opener === line && !found.has(n)) found.set(n, webUrl(item.post.uri));
      }
    }
    cursor = res.data.cursor;
    if (!cursor) break;
  }
  return found;
}

// Turns https://bsky.app/profile/<handle or did>/post/<rkey> into the { uri, cid } a quote needs.
async function resolvePost(atp, url) {
  const m = /bsky\.app\/profile\/([^/]+)\/post\/([^/?#]+)/.exec(url);
  if (!m) fail(`KITCHEN_NOTES_INTRO_POST should look like https://bsky.app/profile/you.bsky.social/post/abc123, not ${url}.`);
  const [, actor, rkey] = m;
  const did = actor.startsWith('did:') ? actor : (await atp.resolveHandle({ handle: actor })).data.did;
  const res = await atp.getPost({ repo: did, rkey });
  return { uri: res.uri, cid: res.cid };
}

function webUrl(uri) {
  const rkey = uri.split('/').pop();
  return `https://bsky.app/profile/${env.BLUESKY_HANDLE}/post/${rkey}`;
}

// Width and height from a PNG's IHDR chunk, so Bluesky shows the screenshot uncropped.
function pngSize(bytes) {
  const signature = '89504e470d0a1a0a';
  if (bytes.subarray(0, 8).toString('hex') !== signature) fail(`${post.img} must be a PNG file.`);
  return { width: bytes.readUInt32BE(16), height: bytes.readUInt32BE(20) };
}

function describeFacets(text) {
  const parts = (text.facets ?? []).flatMap(f => f.features.map(feature => feature.uri ?? `#${feature.tag}`));
  return parts.length ? parts.join(', ') : '(none)';
}

function fail(message) {
  console.error(message);
  process.exit(1);
}
