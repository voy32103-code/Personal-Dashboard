// Run with NR_BASE_URL, NR_OWNER_EMAIL and NR_OWNER_PASSWORD on an isolated local instance.
// Upload responses are intercepted, so this test doesn't write to Cloudinary or the database.
const assert = require("node:assert/strict");
const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const {chromium} = require("playwright-core");
const base = new URL(process.env.NR_BASE_URL);
if (!["127.0.0.1", "localhost"].includes(base.hostname)) throw Error("Local instance required");

function wave(seed) {
  const bytes = Buffer.alloc(8044, seed);
  bytes.write("RIFF");
  bytes.writeUInt32LE(bytes.length - 8, 4);
  bytes.write("WAVEfmt ", 8);
  bytes.writeUInt32LE(16, 16);
  bytes.writeUInt16LE(1, 20);
  bytes.writeUInt16LE(1, 22);
  bytes.writeUInt32LE(8000, 24);
  bytes.writeUInt32LE(8000, 28);
  bytes.writeUInt16LE(1, 32);
  bytes.writeUInt16LE(8, 34);
  bytes.write("data", 36);
  bytes.writeUInt32LE(8000, 40);
  return bytes;
}

(async () => {
  const browser = await chromium.launch({
    executablePath: process.env.NR_CHROME || "C:/Program Files/Google/Chrome/Application/chrome.exe",
    args: ["--mute-audio", "--disable-gpu"]
  });
  const folder = fs.mkdtempSync(path.join(os.tmpdir(), "radio-fixtures-"));
  try {
    fs.mkdirSync(path.join(folder, "album"));
    fs.writeFileSync(path.join(folder, "One.wav"), wave(5));
    fs.writeFileSync(path.join(folder, "album", "Copy.wav"), wave(5));
    fs.writeFileSync(path.join(folder, "album", "Two.wav"), wave(6));
    fs.writeFileSync(path.join(folder, "readme.txt"), "skip");
    const p = await browser.newPage();
    const errors = [];
    p.on("pageerror", e => errors.push(e.message));
    p.setDefaultTimeout(15000);
    const url = new URL("/Portfolio/Import", base).href;
    await p.goto(url);
    assert.equal(new URL(p.url()).pathname, "/Login");
    await p.fill("#Email", process.env.NR_OWNER_EMAIL);
    await p.fill("#Password", process.env.NR_OWNER_PASSWORD);
    await p.locator(".nr-login form:not(.external) button[type=submit]").click();
    await p.goto(url);
    let attempts = 0;
    await p.route(url + "?handler=Catalogue", route => route.fulfill({json: []}));
    await p.route(url, async route => {
      assert.equal(route.request().method(), "POST");
      if (++attempts === 1) return route.abort("failed");
      await route.fulfill({json:{id:attempts}});
    });
    const waitIdle = () => p.waitForFunction(() => !document.querySelector("#clear-batch").disabled);
    const count = state => p.locator('[data-state="' + state + '"]').count();
    await p.setInputFiles("#folder", folder);
    await p.waitForSelector("#upload-batch:enabled");
    assert.equal(await count("duplicate"), 1);
    assert.equal(await count("ready"), 2);
    assert.equal(await p.locator(".tape-row").count(), 3);
    for (const [width,height] of [[390,844],[911,392],[1093,494],[1366,648],[1920,1080]]) {
      await p.setViewportSize({width,height});
      assert.ok(await p.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    }
    await p.click("#upload-batch");
    await waitIdle();
    assert.equal(await count("error"), 1);
    assert.equal(await count("done"), 1);
    await p.click("#retry-batch");
    await waitIdle();
    assert.equal(await count("done"), 2);
    assert.equal(attempts, 3);
    await p.click("#clear-batch");
    await p.evaluate(bytes => {
      const transfer = new DataTransfer();
      transfer.items.add(new File([new Uint8Array(bytes)], "Drop.wav", {type:"audio/wav"}));
      document.querySelector(".intake").dispatchEvent(new DragEvent("drop", {dataTransfer:transfer}));
    }, [...wave(7)]);
    await p.waitForSelector("#upload-batch:enabled");
    assert.equal(await p.inputValue('[data-field="title"]'), "Drop");
    assert.deepEqual(errors, []);
    console.log("Music import passed: login, nested folder, duplicates, retry, drop and 5 viewport sizes");
  } finally {
    await browser.close();
    for (const name of ["One.wav", "readme.txt", "album/Copy.wav", "album/Two.wav"]) {
      fs.rmSync(path.join(folder, name), {force:true});
    }
    fs.rmdirSync(path.join(folder, "album"));
    fs.rmdirSync(folder);
  }
})().catch(error => { console.error(error); process.exitCode = 1; });
