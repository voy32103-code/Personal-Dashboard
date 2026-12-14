// Run against an isolated Razor Pages instance with NR_BASE_URL and Playwright Core available.
const { chromium } = require("playwright-core");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");

(async () => {
  const base = process.env.NR_BASE_URL;
  if (!base || !["localhost", "127.0.0.1"].includes(new URL(base).hostname))
    throw Error("Use a local test instance.");
  const browser = await chromium.launch({
    executablePath:
      process.env.NR_CHROME || "C:/Program Files/Google/Chrome/Application/chrome.exe",
    headless: true,
    args: ["--disable-background-networking", "--mute-audio"],
  });
  const page = await browser.newPage();
  const errors = [];
  let counts = 0;
  page.on("pageerror", (error) => errors.push(error.message));
  page.on("request", (request) => {
    if (request.url().includes("CountPlay")) counts++;
  });
  const output = process.env.NR_SCREENSHOTS || path.join(process.cwd(), "work", "scenes");
  fs.mkdirSync(output, { recursive: true });
  try {
    for (const width of [1440, 390]) {
      await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
      await page.goto(base, { waitUntil: "networkidle" });
      const hero = page.locator(".nr-hero-art[data-night-scene]");
      await hero.locator(".nr-scene-canvas > svg").waitFor();
      assert.match(
        await hero
          .locator(".nr-scene-canvas")
          .evaluate((el) => getComputedStyle(el).backgroundImage),
        /A01-Phong-dem\.png/,
      );
      const palettes = new Set();
      for (const id of ["rain", "citypop", "shanghai", "sunset", "moon"]) {
        await hero.locator('[data-scene-choice="' + id + '"]').click();
        await page.waitForFunction(
          (id) =>
            [...document.querySelectorAll("[data-night-scene]")].every(
              (host) => host.dataset.scene === id,
            ),
          id,
        );
        assert.ok(
          await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1),
        );
        assert.equal(
          await hero.locator('[data-scene-choice="' + id + '"]').getAttribute("aria-pressed"),
          "true",
        );
        assert.equal(await page.locator("html").getAttribute("data-theme"), id);
        palettes.add(
          await page.evaluate(() =>
            getComputedStyle(document.documentElement).getPropertyValue("--nr-bg"),
          ),
        );
        if (id === "rain") {
          const time = await hero
            .locator(".scene-rain")
            .evaluate((el) => el.getAnimations()[0].currentTime);
          await page.waitForTimeout(150);
          const later = await hero
            .locator(".scene-rain")
            .evaluate((el) => el.getAnimations()[0].currentTime);
          assert.ok(later > time, "The rain animation should advance");
        }
        await page.locator(".nr-hero").screenshot({
          path: path.join(output, id + "-" + width + ".png"),
        });
      }
      assert.equal(palettes.size, 5);
      await page.locator("[data-open-radio]").first().click();
      const deck = page.locator(".nr-room [data-night-scene]");
      const tray = page.locator(".nrx-more");
      if (await tray.isVisible()) await tray.click();
      await deck.locator('[data-scene-choice="sunset"]').click();
      await page.waitForFunction(
        () => document.querySelector(".nr-hero-art[data-night-scene]").dataset.scene === "sunset",
      );
      await deck.locator("[data-scene-motion]").click();
      assert.ok(
        await page
          .locator("[data-night-scene]")
          .evaluateAll((hosts) => hosts.every((host) => host.classList.contains("scene-still"))),
      );
      assert.equal(await deck.locator("[data-scene-motion]").getAttribute("aria-pressed"), "false");
      const paused = await deck
        .locator(".scene-cloud")
        .evaluate((el) => el.getAnimations()[0].currentTime);
      await page.waitForTimeout(150);
      const still = await deck
        .locator(".scene-cloud")
        .evaluate((el) => el.getAnimations()[0].currentTime);
      assert.ok(Math.abs(still - paused) < 5, "Paused animation should stay still");
      if (await tray.isVisible()) {
        await page.keyboard.press("Escape");
        assert.equal(await tray.getAttribute("aria-expanded"), "false");
      }
      await page.keyboard.press("Escape");
      await page.reload({ waitUntil: "networkidle" });
      await page.waitForSelector('[data-night-scene][data-scene="sunset"] svg');
      assert.equal(
        await page.locator(".nr-hero-art [data-scene-motion]").getAttribute("aria-pressed"),
        "false",
      );
      await page.locator(".nr-hero-art [data-scene-motion]").click();
      await page.emulateMedia({ reducedMotion: "reduce" });
      await page.waitForFunction(
        () => document.querySelector(".nr-hero-art [data-scene-motion]").disabled,
      );
      assert.equal(
        await page
          .locator(".nr-hero-art .scene-cloud")
          .evaluate((element) => getComputedStyle(element).animationName),
        "none",
      );
      await page.emulateMedia({ reducedMotion: "no-preference" });
      await page.waitForFunction(
        () => !document.querySelector(".nr-hero-art [data-scene-motion]").disabled,
      );
    }
    // Changing several scenes quickly must keep the last request.
    const hero = page.locator(".nr-hero-art");
    await hero.locator('[data-scene-choice="rain"]').click();
    await hero.locator('[data-scene-choice="moon"]').click();
    await page.waitForSelector('.nr-hero-art[data-scene="moon"] svg');
    const identifiers = await page
      .locator("[data-night-scene] svg [id]")
      .evaluateAll((elements) => elements.map((el) => el.id));
    assert.equal(new Set(identifiers).size, identifiers.length);
    // Settings apply across Razor navigations and store only a plain-text nickname.
    await page.locator(".nr-theme-trigger").click();
    await page.locator('#nr-themes [data-scene-choice="shanghai"]').click();
    await page.waitForSelector('html[data-theme="shanghai"] .scene-lantern');
    await page.locator("#nr-nickname").fill("Lan <3");
    await page.locator("#nr-greeting button").click();
    assert.equal(await page.locator("[data-guest]").textContent(), "Lan <3");
    await page.keyboard.press("Escape");
    assert.equal(await page.locator("#nr-themes").isVisible(), false);
    await page.goto(new URL("/Login", base).href);
    await page.waitForSelector('[data-night-scene="radio"][data-scene="shanghai"]', {
      state: "attached",
    });
    assert.match(
      await page.locator(".nr-login").evaluate((el) => getComputedStyle(el).backgroundImage),
      /dang-nhap-trai\.png/,
    );
    assert.equal(await page.locator("html").getAttribute("data-theme"), "shanghai");
    assert.equal(await page.locator('img[src$="room.svg"],img[src$="letter.svg"]').count(), 0);
    await page.locator(".nr-theme-trigger").click();
    await page.locator('#nr-themes [data-scene-choice="citypop"]').click();
    await page.waitForFunction(() => document.documentElement.dataset.theme === "citypop");
    await page.goto(base);
    await page.waitForSelector('.nr-hero-art[data-scene="citypop"] .scene-train');
    assert.equal(await page.locator("[data-guest]").textContent(), "Lan <3");
    await page.locator(".nr-theme-trigger").click();
    await page.locator("#nr-nickname").fill("");
    await page.locator("#nr-greeting button").click();
    assert.equal(await page.locator("[data-guest]").textContent(), "bạn");
    assert.equal(await page.evaluate(() => localStorage.getItem("nightRadio.nickname.v1")), null);
    await page.keyboard.press("Escape");

    // Unavailable artwork preserves the displayed scene. A retry must succeed.
    await page.route(
      "**/scenes/shanghai.svg",
      (route) => route.fulfill({ status: 503, body: "" }),
      { times: 1 },
    );
    await hero.locator('[data-scene-choice="shanghai"]').click();
    await hero.locator(".nr-scene-status:not(.visually-hidden)").waitFor();
    assert.equal(await hero.getAttribute("data-scene"), "citypop");
    await hero.locator('[data-scene-choice="shanghai"]').click();
    await page.waitForSelector('.nr-hero-art[data-scene="shanghai"] .scene-boat');
    assert.equal(counts, 0, "Decorative controls must not create music plays");
    assert.deepEqual(errors, []);
    console.log(
      "SCENES PASSED · 5 themes, nickname, navigation, retry, desktop/mobile, persistence, pause, reduced motion, shared state and no play requests.",
    );
  } finally {
    await browser.close();
  }
})().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
