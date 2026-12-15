// Exercise real Razor views and animations, without using production accounts or tracks.
const { chromium } = require("playwright-core");
const assert = require("node:assert/strict");
const base = new URL(process.env.NR_BASE_URL);
if (!["127.0.0.1", "localhost"].includes(base.hostname)) throw Error("Local instance required");

(async () => {
  const browser = await chromium.launch({
    executablePath: process.env.NR_CHROME || "C:/Program Files/Google/Chrome/Application/chrome.exe",
    args: ["--mute-audio", "--disable-gpu"],
  });
  try {
    const page = await browser.newPage({ reducedMotion: "no-preference" });
    page.setDefaultTimeout(10000);
    const errors = [];
    page.on("pageerror", (error) => errors.push(error.message));
    async function verify(name, moving = true) {
      const art = page.locator('canvas[data-art="' + name + '"]').first();
      await art.waitFor({ state: "visible" });
      const signature = () =>
        art.evaluate((c) => {
          const data = c.getContext("2d").getImageData(0, 0, c.width, c.height).data;
          let hash = 0;
          for (let i = 3; i < data.length; i += 4) hash = (hash * 31 + data[i]) | 0;
          return hash;
        });
      await page.waitForTimeout(140);
      const first = await signature();
      await page.waitForTimeout(370);
      assert.equal(first !== (await signature()), moving, name);
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), name);
    }
    const routes = {
      "/": "A01-Phong-dem",
      "/Room/focus": "focus",
      "/Room/mochi": "cat",
      "/Room/map": "town",
      "/Room/computer": "monitor",
      "/?Mode=library": "ke-bang",
      "/?SearchString=mck": "tim-kiem",
      "/Login": "dang-nhap-trai",
      "/Privacy": "bao-mat",
      "/Error": "meo-roi-bang",
    };
    for (const width of [1366, 390]) {
      await page.setViewportSize({ width, height: width === 390 ? 844 : 768 });
      for (const [route, name] of Object.entries(routes)) {
        await page.goto(new URL(route, base).href);
        await verify(name);
      }
      await page.goto(new URL("/Contact", base).href);
      await verify(width === 390 ? "thu-tay-mobile" : "thu-tay");
      console.log("Animated artwork passed at", width);
    }
    await page.goto(base.href);
    await page.locator(".nr-hero-art [data-scene-motion]").click();
    await verify("A01-Phong-dem", false);
    await page.goto(new URL("/Room/mochi", base).href);
    await verify("cat", false);
    await page.getByRole("button", { name: "Đổi cảnh và cá nhân hóa" }).click();
    await page.locator("#nr-themes [data-scene-motion]").click();
    await page.keyboard.press("Escape");
    await verify("cat");
    await page.emulateMedia({ reducedMotion: "reduce" });
    await verify("cat", false);
    assert.deepEqual(errors, []);
    console.log("Shared preference, reduced motion and error checks passed");
  } finally {
    await browser.close();
  }
})().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
