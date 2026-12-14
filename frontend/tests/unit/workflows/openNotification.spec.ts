import { expect, test } from '@playwright/test';
import { openNotification } from '../../../src/app/workflows/openNotification.js';
import { gate } from '../../support/async.js';

for (const outcome of ['read', 'expired', 'error']) {
  for (const active of [true, false]) {
    test(`notification ${outcome} on ${active ? 'current' : 'abandoned'} page`, async () => {
      const response = gate();
      let current = true;
      const effects: string[] = [];
      const pending = openNotification({
        markAsRead: async () => {
          await response.promise;
          if (outcome === 'error') throw new Error('failed');
          return outcome === 'read';
        },
        canNavigate: () => current,
        showTicket: () => effects.push('open'),
        reportError: message => effects.push(message),
      });
      current = active;
      response.release();
      await pending;
      const expected = active && outcome !== 'expired' ? [outcome === 'read' ? 'open' : 'failed'] : [];
      expect(effects).toEqual(expected);
    });
  }
}
