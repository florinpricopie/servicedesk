import { expect, test } from '@playwright/test';
import { createRequest } from '../../../src/app/workflows/createRequest.js';
import { gate } from '../../support/async.js';

for (const state of ['current', 'navigated', 'signed out', 'failed']) {
  test(`creation effects when the request is ${state}`, async () => {
    const response = gate();
    const effects: string[] = [];
    let current = true;
    let samePage = true;
    const pending = createRequest({
      create: async () => { await response.promise; return state === 'failed' ? null : { id: 8 }; },
      isCurrent: () => current,
      navigationIsCurrent: () => samePage,
      showCreatedTicket: id => effects.push(`open ${id}`),
      refreshCredits: async () => { effects.push('credits'); },
    });
    expect(effects).toEqual([]);
    current = state !== 'signed out';
    samePage = state !== 'navigated';
    response.release();
    await pending;
    const expected = state === 'current' ? ['open 8', 'credits'] : state === 'navigated' ? ['credits'] : [];
    expect(effects).toEqual(expected);
  });
}
