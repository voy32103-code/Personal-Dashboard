// Run against a local test database with two playable tracks and a project.
const { chromium } = require("playwright-core");
const assert = require("node:assert/strict");
const base = new URL(process.env.NR_BASE_URL);
if (!["127.0.0.1", "localhost"].includes(base.hostname))
  throw Error("Local instance required");
const url = base.origin;
async function test(b, scenario) {
  const p = await b.newPage({ viewport: { width: 1440, height: 900 } });
  const errors = [],
    posts = [];
  p.setDefaultTimeout(10000);
  p.on("pageerror", (e) => errors.push(e.message));
  p.on("request", (r) => {
    if (r.method() === "POST" && r.url().includes("CountPlay"))
      posts.push(r.url());
  });
  const go = (route) => p.goto(url + route),
    click = (s) => p.locator(s).first().click(),
    wait = (ms) => p.waitForTimeout(ms);
  try {
    await scenario({ p, b, click, go, wait, errors, posts });
    assert.deepEqual(errors, []);
  } finally {
    await p.context().close();
  }
}
async function studio({ p, click, go, wait, errors, posts }) {
  await go("/Room");
  await p.setViewportSize({ width: 1440, height: 900 });
  await p.emulateMedia({ reducedMotion: "no-preference" });
  const motion = ".motion-switch";
  await p.waitForSelector(motion + '[data-paused="false"]');
  // Sample only the window panes. The lamp and clock should not affect the check.
  const rain = () => p.evaluate(() => {
    const ctx = document.querySelector(".study-motion").getContext("2d");
    return Array.from(ctx.getImageData(660, 30, 152, 135).data).filter((_, i) => i % 4 === 3);
  });
  const moving = await rain();
  await wait(350);
  assert.notDeepEqual(await rain(), moving);
  await click(motion);
  const frozen = await rain();
  await wait(350);
  assert.deepEqual(await rain(), frozen);
  await p.reload();
  await p.waitForSelector(motion + '[data-paused="true"]');
  await click(motion);
  await p.focus(".spot-computer");
  await p.keyboard.press("Enter");
  await p.waitForSelector(".files");
  const id = await p.locator("[data-file]").first().getAttribute("data-file");
  await click("[data-file]");
  assert.equal(
    await p.getAttribute("article:visible a.key", "href"),
    "/Portfolio/Details/" + id,
  );
  await p.goBack();
  await p.goForward();
  assert.ok(p.url().endsWith("id=" + id));
  await p.keyboard.press("Escape");
  await p.keyboard.press("Escape");
  assert.equal(
    await p.evaluate(() => document.activeElement.className),
    "spot spot-computer",
  );
  await click(".spot-lamp");
  await click('[data-option="1"]');
  await click('[data-tone="1"]');
  await click("#decor .lilac");
  assert.equal(await p.getAttribute(".study-art", "data-tone"), "0");
  await click(".decorate");
  await click('[data-option="1"]');
  await click('[data-tone="1"]');
  for (const kind of ["plant", "chair"]) {
    await click("[data-kind=" + kind + "]");
    await click('[data-option="2"]');
  }
  await click("#save-room");
  await p.reload();
  await p.waitForSelector(".custom-lamp");
  assert.equal(await p.getAttribute(".study-art", "data-tone"), "1");
  await click(".spot-cat");
  for (const i of [0, 1, 2]) await click('[data-care="' + i + '"]');
  await p.reload();
  assert.deepEqual(
    await p.locator("meter").evaluateAll((ms) => ms.map((m) => m.value)),
    [9, 8, 10],
  );
  await click(".back");
  await click(".spot-radio");
  await click("#nr-queue-list button");
  await wait(500);
  await p.keyboard.press("Escape");
  await click(motion);
  assert.equal(await p.evaluate(() => audio.paused), false);
  await click(motion);
  await click(".spot-cat");
  assert.equal(await p.evaluate(() => audio.paused), false);
  await p.addInitScript(() => {
    Object.defineProperty(window, "localStorage", {
      get() {
        throw new Error("disabled");
      },
    });
  });
  await go("/Room/decor");
  await click("#save-room");
  assert.equal(await p.locator("audio").count(), 1);
  assert.deepEqual(errors, []);
  assert.equal(posts.length, 1);
}
async function focus({ p, click, go, wait, errors, posts }) {
  await go("/Room/focus");
  await p.locator("#new-task input").fill("<b>demo</b>");
  await click("#new-task button");
  await click("#tasks input");
  await p.reload();
  assert.equal(await p.isChecked("#tasks input"), true);
  await click("#tasks input");
  await click("#tasks button");
  assert.equal(await p.locator("#tasks li").count(), 0);
  await click(".btn-play-round");
  await p.waitForFunction(() => !audio.paused);
  await click("#run-timer");
  await wait(1500);
  await p.reload();
  await p.waitForFunction(() =>
    document.querySelector("#remaining").textContent.startsWith("24"),
  );
  await click(".btn-play-round");
  await click("#run-timer");
  const frozen = await p.textContent("#remaining");
  await wait(1200);
  assert.equal(await p.textContent("#remaining"), frozen);
  await p.locator("[data-sound]").evaluateAll((es) =>
    es.forEach((e, i) => {
      e.value = 10 + i;
      e.dispatchEvent(new Event("input"));
    }),
  );
  assert.equal(await p.evaluate(() => audio.paused), false);
  await click("#run-timer");
  await p.evaluate(() => {
    let now = Date.now();
    Date.now = () => now + 1500000;
  });
  await wait(1100);
  assert.equal(await p.textContent("#remaining"), "00:00");
  await p.reload();
  assert.ok((await p.textContent("#sessions")).includes("1"));
  await click("#reset-timer");
  assert.equal(await p.textContent("#remaining"), "25:00");
  assert.deepEqual(errors, []);
  assert.equal(posts.length, 2);
}
async function listening({ p, b, errors, wait, posts }) {
  const urlMap = "/Room/map";
  const watch = (q) => {
    q.on("pageerror", (e) => errors.push(e.message));
    q.on("console", (m) => {
      if (m.type() === "error") console.log(m.text().slice(0, 200));
    });
    q.setDefaultTimeout(6400);
  };
  const guestPage = async () => {
    const q = await b.newPage({ viewport: { width: 1440, height: 900 } });
    watch(q);
    await q.addInitScript(() => {
      window.WebSocket = class extends WebSocket {
        constructor(...args) {
          super(...args);
          window.testSocket = this;
        }
      };
    });
    return q;
  };
  const openRoom = async (q, name) => {
    await q.goto(url + urlMap);
    await q.click("#new-room");
    await q.fill("#create-room input", name);
    await q.click("#create-room .peach");
    await q.waitForSelector("#leave");
    return new URL(q.url()).searchParams.get("id");
  };
  watch(p);
  await p.goto(url + "/Room");
  const [trackA, trackB] = await p.evaluate(() => playlist.map((s) => s.id));
  assert.ok(trackA && trackB);
  await p.setViewportSize({ width: 1440, height: 900 });
  const send = async (q, text) => {
    await q.fill("#send input", text);
    await q.click("#send button");
  };
  const other = await guestPage(),
    late = await guestPage();
  const first = await openRoom(p, "Đêm mưa");
  const second = await openRoom(other, "Góc code");
  await late.goto(url + urlMap + "?id=" + first);
  await late.waitForSelector(".chosen button");
  console.log("created", !!first, !!second);
  await send(p, "Chào cả nhà!");
  await p.click(".btn-play-round");
  await p.waitForFunction(() => audio.currentTime > 0.5);
  await wait(400);
  assert.equal(await late.evaluate(() => audio.paused), true);
  await late.click(".chosen button");
  await late.waitForSelector("#leave");
  await wait(400);
  if (await late.isVisible("#hear")) await late.click("#hear");
  await late.waitForFunction(() => audio.currentTime > 0.2 && !audio.paused);
  await send(late, "Bài này chill quá!");
  await send(p, "<b>Mình thích tiếng mưa.</b>");
  await wait(400);
  console.log(
    "joined",
    await p.textContent("#headcount"),
    await late.textContent("#messages"),
    errors,
  );

  assert.match(await late.textContent("#messages"), /<b>/);
  assert.equal(await late.locator("#messages b").count(), 0);
  assert.equal(await other.evaluate(() => audio.paused), true);
  assert.doesNotMatch(await other.textContent("#messages"), /Mình/);
  await p.click(".btn-play-round");
  await late.waitForFunction(() => audio.paused);
  await p.evaluate(() => {
    audio.currentTime = 10;
    sendSignalRSeek(10);
  });
  await late.waitForFunction(
    () => audio.paused && Math.abs(audio.currentTime - 10) < 0.2,
  );
  await p.click('.nr-playback [aria-label="Bài tiếp"]');
  await late.waitForFunction(
    () => !audio.paused && playlist[currentIndex].id === playlist[1].id,
  );
  await late.click("#show-queue");
  await late
    .locator("#shared-queue div")
    .last()
    .locator("button")
    .last()
    .click();
  await p.waitForFunction(() => playlist[0].id === playlist[currentIndex].id);
  assert.equal(await other.evaluate(() => playlist[0].id), trackA);
  console.log("queue/next/pause/seek isolated");
  await late.evaluate(() => window.testSocket.close(4000));
  await late.waitForFunction(() =>
    document.querySelector("#members").textContent.includes("3"),
  );
  await late.click("#show-chat");
  await send(late, "reconnected");
  await p.waitForFunction(() =>
    document.querySelector("#messages").textContent.includes("reconnected"),
  );
  console.log("reconnected", await p.textContent("#members"));
  await late.click("#leave");
  await p.waitForFunction(() =>
    document.querySelector("#headcount").textContent.startsWith("1"),
  );
  await late.waitForSelector(".place");
  await p.click("#leave");
  await late.waitForFunction(
    () => document.querySelectorAll(".place").length === 1,
  );
  await late.goto(url + "/Room/map?id=" + first);
  await late.waitForFunction(() =>
    document.querySelector("#town-notice").textContent.includes("đã đóng"),
  );
  assert.deepEqual(errors, []);
  assert.equal(posts.length, 2);
  await other.context().close();
  await late.context().close();
}
(async () => {
  const browser = await chromium.launch({
    executablePath:
      process.env.NR_CHROME ||
      "C:/Program Files/Google/Chrome/Application/chrome.exe",
    headless: true,
    args: ["--mute-audio", "--disable-gpu", "--renderer-process-limit=2"],
  });
  try {
    for (const scenario of [studio, focus, listening]) {
      await test(browser, scenario);
      console.log(scenario.name, "passed");
    }
  } finally {
    await browser.close();
  }
})().catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
