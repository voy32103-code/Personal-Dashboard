// Run against an isolated instance. No database setup or production credentials are embedded.
const { chromium } = require('playwright-core');
const assert = require('node:assert/strict');
const path = require('node:path');
const fs = require('node:fs');
(async () => {
 const base = process.env.NR_BASE_URL;
 if (!base || !['127.0.0.1','localhost'].includes(new URL(base).hostname)) throw Error('Set NR_BASE_URL to a local test instance.');
 const browser = await chromium.launch({executablePath:process.env.NR_CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true});
 const output = process.env.NR_SCREENSHOTS || path.join(process.cwd(),'work','night-radio');
 fs.mkdirSync(output,{recursive:true});
 const page = await browser.newPage();
 const errors = [];
 page.on('pageerror',error=>errors.push(error.message));
 try {
 for(const width of [1440,390]){
 await page.setViewportSize({width,height:width===390?844:900});
 for(const [name,route,status] of [['home','/',200],['library','/?Mode=library',200],['profile','/Profile',200],['contact','/Contact',200],['login','/Login',200],['privacy','/Privacy',200],['missing','/not-a-route',404]]){
 const response=await page.goto(new URL(route,base).href);assert.equal(response.status(),status);
 assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
 await page.screenshot({path:path.join(output,name+'-'+width+'.png'),fullPage:true});
 }
 }
 await page.goto(base);await page.locator('[data-open-radio]').first().click();await page.keyboard.press('Escape');
 assert.equal(await page.locator('body').evaluate(body=>body.classList.contains('radio-open')),false);
 assert.deepEqual(errors,[]);
 console.log('Night Radio browser checks passed.');
 } finally { await browser.close(); }
})().catch(error=>{console.error(error);process.exitCode=1;});
