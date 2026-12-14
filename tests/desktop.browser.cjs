// NR_BASE_URL points at the local app. Sizes are browser viewports, excluding OS/browser chrome.
const { chromium } = require("playwright-core");
const assert = require("node:assert/strict");
const base = new URL(process.env.NR_BASE_URL);
if (!["127.0.0.1", "localhost"].includes(base.hostname))
  throw Error("Local instance required");

const sizes = [
  [900, 600], [960, 540], [1024, 600], [1280, 620], [1366, 650],
  [1440, 900], [1536, 730], [1920, 960], [2560, 1080],
];
const routes = {
  "/": ".hero-actions",
  "/?Mode=library": ".shelf-head",
  "/?SearchString=MCK": ".results .shelf-search button",
  "/Profile": ".bio-actions",
  "/Contact": "#btn-submit",
  "/Login": ".nr-login form:not(.external) button[type=submit]",
  "/Room": ".decorate",
  "/Room/decor": "#save-room",
  "/Room/mochi": ".mochi .actions",
  "/Room/focus": "#run-timer",
  "/Room/computer": ".screen",
  "/Room/map": "#new-room",
};

async function check(page, route, selector) {
  const response = await page.goto(new URL(route, base).href);
  assert.equal(response.status(), 200, route);
  await page.locator(selector).first().waitFor({ state: "visible" });
  await page.evaluate(() => document.fonts.ready);
  assert.equal(await page.locator("#audio-player").count(), 1);
  const targets = [selector];
  if (route === "/" && await page.locator(".discover .shelf-card").count())
    targets.push(".discover .shelf-card");

  for (const [width, height] of sizes) {
    const label = route + " " + width + "x" + height;
    await page.setViewportSize({ width, height });
    await page.evaluate(() => {
      window.scrollTo(0, 0);
      return new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
    });
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), label);
    const dock = await page.locator(".player-bar").boundingBox();
    const header = await page.locator(".nr-header").boundingBox();
    assert.ok(dock && dock.y + dock.height <= height + 1 && dock.x >= 0 &&
      dock.x + dock.width <= width + 1, label + " player bounds");
    if (route.includes("SearchString")) {
      const lines = await page.locator(selector + " span").evaluate(span => {
        const range = document.createRange();
        range.selectNodeContents(span);
        return range.getClientRects().length;
      });
      assert.equal(lines, 1, label + " search label wrapped");
    }
    for (const target of targets) {
      const box = await page.locator(target).first().boundingBox();
      assert.ok(box && box.y >= header.y + header.height - 1 && box.y + box.height <= dock.y + 1 &&
        box.x >= -1 && box.x + box.width <= width + 1, label + " " + target + " " + JSON.stringify(box));
    }
  }
}

(async () => {
  const browser = await chromium.launch({
    executablePath: process.env.NR_CHROME || "C:/Program Files/Google/Chrome/Application/chrome.exe",
    args: ["--mute-audio", "--disable-gpu"],
  });
  try {
    const page = await browser.newPage({ reducedMotion: "reduce" });
    page.setDefaultTimeout(10000);
    for (const [route, selector] of Object.entries(routes)) await check(page, route, selector);
    console.log(Object.keys(routes).length + " desktop routes passed at " + sizes.length + " sizes");
  } finally {
    await browser.close();
  }
})().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
