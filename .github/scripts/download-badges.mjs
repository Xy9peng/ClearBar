// 仅汇总 GitHub 公开发行附件。每页校验通过后才能替换上一组徽章。
import { readFile, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';

const badges = {
  'zh-CN': ['下载量', 44],
  'zh-TW': ['下載次數', 55], 'zh-HK': ['下載次數', 55], 'yue-HK': ['下載次數', 55],
  'en-US': ['Downloads', 72], 'en-GB': ['Downloads', 72], 'de-DE': ['Downloads', 72],
  'ja-JP': ['ダウンロード数', 89], 'ko-KR': ['다운로드 수', 70],
  'ru-RU': ['Загрузки', 66], 'vi-VN': ['Lượt tải', 57], 'pl-PL': ['Pobrania', 62]
};

async function releasePage(page) {
  const headers = { Accept: 'application/vnd.github+json' };
  if (process.env.GH_TOKEN) headers.Authorization = 'Bearer ' + process.env.GH_TOKEN;
  const response = await fetch('https://api.github.com/repos/Xy9peng/ClearBar/releases?per_page=100&page=' + page,
    { headers, redirect: 'error', signal: AbortSignal.timeout(30000) });
  if (!response.ok) throw new Error('GitHub Releases HTTP ' + response.status);
  return response.json();
}

function svg(label, left, total) {
  const width = left + 12 + String(total).length * 8;
  return `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="20" role="img" aria-label="${label}: ${total}">
  <title>${label}: ${total}</title>
  <clipPath id="corners"><rect width="${width}" height="20" rx="3"/></clipPath>
  <g clip-path="url(#corners)">
    <rect width="${left}" height="20" fill="#555"/>
    <rect x="${left}" width="${width-left}" height="20" fill="#23956d"/>
  </g>
  <g fill="white" font-family="Verdana,DejaVu Sans,sans-serif" font-size="11" text-anchor="middle">
    <text x="${left/2}" y="14">${label}</text>
    <text x="${(left+width)/2}" y="14">${total}</text>
  </g>
</svg>\n`;
}

export async function updateBadges(folder, getPage = releasePage) {
  const seen = new Set();
  let total = 0;
  for (let page = 1; ; page++) {
    const releases = await getPage(page);
    if (!Array.isArray(releases)) throw new Error('Missing release list');
    for (const release of releases) {
      if (release.draft === true) continue;
      if (release.draft !== false || !Array.isArray(release.assets)) throw new Error('Incomplete release');
      for (const { id, state, download_count: count } of release.assets) {
        if (!Number.isSafeInteger(id) || seen.has(id) || state !== 'uploaded' ||
            !Number.isSafeInteger(count) || count < 0) throw new Error('Incomplete or duplicate asset');
        seen.add(id);
        total += count;
      }
    }
    if (releases.length < 100) break;
  }
  if (!Number.isSafeInteger(total) || total < 1) throw new Error('Empty or invalid total');

  // 若上游返回残缺列表，保留已发布的数字，等待复核。
  const previous = await readFile(join(folder, 'zh-CN.svg'), 'utf8').catch(error => {
    if (error.code !== 'ENOENT') throw error;
    return '';
  });
  if (total < Number(previous.match(/: (\d+)<\/title>/)?.[1] ?? 0)) throw new Error('Download total decreased');
  for (const [lang, [label, left]] of Object.entries(badges)) {
    await writeFile(join(folder, lang + '.svg'), svg(label, left, total));
  }
  console.log(`Checked ${seen.size} public assets, ${total} downloads`);
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  await updateBadges(process.argv[2]);
}
