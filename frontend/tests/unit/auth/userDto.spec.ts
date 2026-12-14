import { expect, test } from '@playwright/test';
import { LoginResponseDtoSchema, UserDtoSchema } from '../../../src/features/auth/api/contracts/userDto.js';

const user = { id: 1, name: 'Alex', email: 'alex@example.com', role: 'Client', credits: 0 };

test('login and account lookup use the same user contract', () => {
  expect(UserDtoSchema.parse(user)).toEqual(user);
  expect(LoginResponseDtoSchema.safeParse({ user, token: '' }).success).toBe(false);
  for (const invalid of [{ ...user, role: 'Other' }, { ...user, credits: '3' }]) {
    expect(UserDtoSchema.safeParse(invalid).success).toBe(false);
    expect(LoginResponseDtoSchema.safeParse({ user: invalid, token: 'session' }).success).toBe(false);
  }
});
