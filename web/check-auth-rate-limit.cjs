async page => {
  const base = 'http://127.0.0.1:4178', errors = [];
  let calls = 0, retry = '37', status = 429;
  page.on('pageerror', error => errors.push(error.message));
  await page.route('**/api/**', route => route.fulfill({ status: 503 }));
  await page.route('**/api/auth/*', route => {
    calls++;
    return route.fulfill({ status, headers: retry ? { 'Retry-After': retry } : {},
      contentType: 'application/problem+json', body: JSON.stringify({ status, code: 'RATE_LIMITED' }) });
  });
  await page.goto(base + '/login');
  await page.getByLabel('Email', { exact: true }).fill('ui@example.invalid');
  await page.getByLabel('Mật khẩu', { exact: true }).fill('Fixture-password-123');
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  await page.getByRole('alert').filter({ hasText: 'chờ 37 giây' }).waitFor();
  if (await page.getByLabel('Email', { exact: true }).inputValue() !== 'ui@example.invalid') throw Error('Lost email');
  if (await page.getByLabel('Mật khẩu', { exact: true }).inputValue() !== 'Fixture-password-123') throw Error('Lost password');
  if (!(await page.getByRole('alert').evaluate(el => el === document.activeElement))) throw Error('Alert not focused');
  await page.clock.install();
  await page.clock.fastForward(40000);
  if (calls !== 1) throw Error('Automatic retry');
  retry = 'invalid';
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  await page.getByRole('alert').filter({ hasText: 'chờ một lúc' }).waitFor();
  retry = new Date(await page.evaluate(() => Date.now()) + 60000).toUTCString();
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  await page.getByRole('alert').filter({ hasText: /chờ \d+ giây/ }).waitFor();
  await page.getByRole('link', { name: 'Tạo tài khoản', exact: true }).click();
  await page.getByLabel('Họ tên', { exact: true }).fill('UI fixture');
  await page.getByLabel('Email', { exact: true }).fill('ui@example.invalid');
  await page.getByLabel('Mật khẩu', { exact: true }).fill('Fixture-password-123');
  await page.getByLabel('Nhập lại mật khẩu', { exact: true }).fill('Fixture-password-123');
  retry = '12';
  await page.getByRole('button', { name: 'Tạo tài khoản', exact: true }).click();
  await page.getByRole('alert').filter({ hasText: 'chờ 12 giây' }).waitFor();
  if (await page.getByLabel('Họ tên', { exact: true }).inputValue() !== 'UI fixture') throw Error('Lost registration fields');
  for (const width of [1440, 768, 390, 320]) {
    await page.setViewportSize({ width, height: 900 });
    if (await page.evaluate(() => document.documentElement.scrollWidth > innerWidth)) throw Error('Overflow ' + width);
  }
  await page.screenshot({ path: 'artifacts/auth-rate-limit-mobile.png', fullPage: true });
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.screenshot({ path: 'artifacts/auth-rate-limit-desktop.png', fullPage: true });
  retry = ''; status = 409;
  await page.getByRole('button', { name: 'Tạo tài khoản', exact: true }).click();
  await page.getByRole('alert').filter({ hasText: 'Email đã được sử dụng' }).waitFor();
  if (errors.length) throw Error(errors.join('; '));
  return { passed: true, mocked: true, calls, checks: ['login/register429', 'Retry-After seconds/date/invalid', 'keeps fields', 'focus alert', 'no auto retry', '409 regression', '320-1440'], errors };
}
