import { expect, test } from '@playwright/test';
import { tokenExpiration } from '../../../src/features/auth/model/jwt.js';

test('session cleanup uses milliseconds for the expiration time', () => {
  const payload = Buffer.from(JSON.stringify({ exp: 1700000000 })).toString('base64url');
  expect(tokenExpiration(`test.${payload}.example`)).toBe(1700000000000);
});

test('missing or malformed expiration data does not schedule local cleanup', () => {
  for (const token of ['', 'test.!.example', 'test.e30.example', `test.${btoa('{"exp":"123"}')}.example`]) {
    expect(tokenExpiration(token)).toBeNull();
  }
});
