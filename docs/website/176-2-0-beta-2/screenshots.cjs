// Takes the screenshots of the 2.0 beta page from the example HTML reports, in light and dark mode at double resolution.
// Usage: PLAYWRIGHT=<path of the playwright module> CHROMIUM=<path of the browser> node screenshots.cjs [name ...]
const fs = require('fs');
const path = require('path');
const { chromium } = require(process.env.PLAYWRIGHT || 'playwright');

const assets = path.resolve(__dirname, '../../../website/src/assets');

// report: example report; area: selectors that must be visible; open: cards to open; hover: element whose popup is shown;
// height: cuts long areas; width: window width.
const shots = {
  'change-map': { report: 'replacement-causes', area: ['section.change-map'] },
  'same-changes': { report: 'replacement-causes', area: ['section.same-changes > h2', '#sc-0'], height: 530 },
  'replacement-causes': { report: 'replacement-causes', area: ['section.replacement-causes'], height: 540 },
  'resource-previews': { report: 'replacement-causes', open: ['r-module-app-azurerm_private_endpoint-sql'], hover: '[interestfor="rp-2"]', area: ['article:has([interestfor="rp-2"]) summary', '#rp-2'] },
  'network-map': { report: 'policies-and-networks', open: ['r-azurerm_virtual_network-shop'], area: ['#r-azurerm_virtual_network-shop'], height: 545 },
  'traffic-matrix': { report: 'network-names', open: ['r-azurerm_network_security_group-web'], area: ['#r-azurerm_network_security_group-web'], height: 572 },
  'access-tree': { report: 'access-tree', area: ['section.access-tree'], height: 620 },
  'conditional-access-flow': { report: 'policies-and-networks', open: ['r-azuread_conditional_access_policy-admins'], area: ['#r-azuread_conditional_access_policy-admins'], height: 620 },
  'lifecycle-timeline': { report: 'policies-and-networks', open: ['r-azurerm_storage_management_policy-logs'], area: ['#r-azurerm_storage_management_policy-logs'], height: 620 },
  'value-explanations': { report: 'replacement-causes', hover: '[interestfor="ex-6"]', area: ['article:has([interestfor="ex-6"]) summary', '[interestfor="ex-6"]', '#ex-6'] },
  'network-names': { report: 'network-names', open: ['r-azurerm_network_security_group-web'], area: ['section.rule-table:has([interestfor="ex-7"])'] },
  'network-name-details': { report: 'network-names', hover: '[interestfor="ex-14"]', area: ['section.rule-table:has([interestfor="ex-14"])', '#ex-14'] },
  'failed-checks': { report: 'comprehensive-demo', area: ['section.checks'] },
  'replace-keep-old': { report: 'comprehensive-demo', open: ['r-azurerm_storage_account-archive'], area: ['#r-azurerm_storage_account-archive'], height: 520 },
  actions: { report: 'comprehensive-demo', open: ['r-azurerm_storage_account-data'], area: ['#r-azurerm_storage_account-data section.resource-actions'] },
  'destroy-reason': { report: 'comprehensive-demo', open: ['r-azurerm_storage_account-legacy'], area: ['#r-azurerm_storage_account-legacy'], height: 420 },
  navigator: { report: 'comprehensive-demo', width: 1440, area: ['nav.navigator'], height: 700 },
};

async function take(browser, name, theme) {
  const shot = shots[name];
  const context = await browser.newContext({ viewport: { width: shot.width || 1100, height: 1500 }, deviceScaleFactor: 2, colorScheme: theme });
  const page = await context.newPage();
  await page.goto(`file://${assets}/reports/${shot.report}.html`);
  await page.evaluate(({ open, hover, area }) => {
    document.body.style.paddingBottom = '1500px'; // room to scroll the last cards to the top
    const show = (e) => { for (let a = e; a; a = a.parentElement) if (a.localName === 'details') a.open = true; };
    for (const id of open || []) for (const d of document.querySelectorAll(`#${CSS.escape(id)} > details`)) d.open = true;
    for (const s of [hover, ...area]) if (s) show(document.querySelector(s)?.parentElement);
  }, shot);
  const target = page.locator(shot.hover || shot.area[0]).first();
  await target.evaluate((e) => e.scrollIntoView({ block: 'start' }));
  await page.evaluate((space) => scrollBy(0, -space), shot.hover ? 420 : 140);
  await page.waitForTimeout(400); // the layout has to be final before a popup chooses its side
  if (shot.hover) await target.hover();
  await page.waitForTimeout(900);
  const clip = await page.evaluate(({ area, height, hover }) => {
    const popup = hover && document.querySelector(':popover-open');
    if (popup && popup.getBoundingClientRect().top < document.querySelector(hover).getBoundingClientRect().top) throw new Error('the popup covers the rows above it');
    const r = area.map((s) => { const e = document.querySelector(s); if (!e) throw new Error(`missing ${s}`); return e.getBoundingClientRect(); }).filter((x) => x.width && x.height);
    if (r.length !== area.length) throw new Error('an area is not visible');
    const pad = 8;
    const left = Math.max(0, Math.min(...r.map((x) => x.left)) - pad);
    const top = Math.max(0, Math.min(...r.map((x) => x.top)) - pad);
    const right = Math.min(innerWidth, Math.max(...r.map((x) => x.right)) + pad);
    const bottom = Math.min(innerHeight, Math.max(...r.map((x) => x.bottom)) + pad, height ? top + height : Infinity);
    return { x: left + scrollX, y: top + scrollY, width: right - left, height: bottom - top };
  }, shot);
  const cdp = await context.newCDPSession(page);
  const { data } = await cdp.send('Page.captureScreenshot', { format: 'webp', quality: 88, clip: { ...clip, scale: 2 } });
  const file = path.join(assets, 'screenshots/2-0', `${name}-${theme}.webp`);
  fs.writeFileSync(file, Buffer.from(data, 'base64'));
  console.log(name, theme, `${Math.round(clip.width)}x${Math.round(clip.height)}`, `${Math.round(fs.statSync(file).size / 1024)} KB`);
  await context.close();
}

(async () => {
  const names = process.argv.slice(2).length ? process.argv.slice(2) : Object.keys(shots);
  const browser = await chromium.launch({ executablePath: process.env.CHROMIUM });
  const jobs = names.flatMap((n) => ['light', 'dark'].map((t) => [n, t]));
  const work = async () => { for (let j = jobs.shift(); j; j = jobs.shift()) await take(browser, ...j).catch((e) => { console.log('FAILED', ...j, e.message.split('\n')[0]); process.exitCode = 1; }); };
  await Promise.all([work(), work(), work(), work()]);
  await browser.close();
})();
