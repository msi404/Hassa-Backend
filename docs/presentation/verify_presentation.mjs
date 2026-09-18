// Artifact QA and PDF export. Uses the repository's existing Playwright dependency.
import { chromium } from '@playwright/test';
import { fileURLToPath, pathToFileURL } from 'node:url';
import path from 'node:path';
import fs from 'node:fs';
import os from 'node:os';

const here = path.dirname(fileURLToPath(import.meta.url));
const bundled = chromium.executablePath();
const edge = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const browser = await chromium.launch(fs.existsSync(bundled) ? {} : { executablePath: edge });
try {
  const page = await browser.newPage({ viewport: { width: 1400, height: 900 } });
  const errors = [];
  page.on('pageerror', error => errors.push(String(error)));
  await page.goto(pathToFileURL(path.join(here, 'Hassa-Backend-Features.html')).href);
  const count = await page.locator('.slide').count();
  if (count !== 22) throw new Error(`Expected 22 slides, found ${count}`);
  if (await page.locator('.slide.active').count() !== 1) throw new Error('Invalid initial slide state');
  await page.keyboard.press('ArrowRight');
  if (await page.locator('#position').innerText() !== '2 / 22') throw new Error('Next navigation failed');
  await page.keyboard.press('End');
  if (await page.locator('#position').innerText() !== '22 / 22') throw new Error('End navigation failed');
  await page.keyboard.press('Home');
  await page.locator('#notes-toggle').click();
  if (!(await page.locator('#notes').isVisible())) throw new Error('Notes toggle failed');
  await page.locator('#notes-toggle').click();
  const screenshotDir = fs.mkdtempSync(path.join(os.tmpdir(), 'hassa-presentation-'));
  const overflow = [];
  for (let i = 0; i < count; i++) {
    await page.locator('#jump').selectOption(String(i));
    const problems = await page.locator('.slide.active').evaluate(slide => {
      const issue = [];
      const box = element => element.getBoundingClientRect();
      for (const card of slide.querySelectorAll('.card')) {
        if (box(card.querySelector('p')).bottom > box(card).bottom - 5) issue.push('card: ' + card.querySelector('h3').textContent);
        if (card.scrollHeight > card.clientHeight + 1) issue.push('card height: ' + card.querySelector('h3').textContent);
      }
      const grid = slide.querySelector('.cards'), takeaway = slide.querySelector('.takeaway');
      if (grid && box(grid).bottom > box(takeaway).top - 5) issue.push('grid overlaps takeaway');
      if (slide.scrollWidth > slide.clientWidth + 1 && !slide.classList.contains('cover')) issue.push('slide width');
      return issue;
    });
    overflow.push(...problems.map(problem => `Slide ${i + 1}: ${problem}`));
    if ([0, 3, 9, 13, 15, 20, 21].includes(i)) {
      await page.locator('#viewport').screenshot({ path: path.join(screenshotDir, `slide-${String(i + 1).padStart(2, '0')}.png`) });
    }
  }
  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForFunction(() => document.getElementById('viewport').getBoundingClientRect().width <= innerWidth);
  const mobileOverflow = await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 1);
  if (mobileOverflow) errors.push('Horizontal overflow at mobile width');
  await page.setViewportSize({ width: 1400, height: 900 });
  await page.waitForFunction(() => document.getElementById('viewport').getBoundingClientRect().width > 1000);
  await page.pdf({ path: path.join(here, 'Hassa-Backend-Features.pdf'), printBackground: true, preferCSSPageSize: true });
  console.log(JSON.stringify({ slides: count, overflow, errors, screenshotDir, pdf: 'Hassa-Backend-Features.pdf' }, null, 2));
  if (overflow.length || errors.length) process.exitCode = 1;
} finally {
  await browser.close();
}
