import { expect, test } from '@playwright/test';
import { readCheckoutReturn, withoutCheckoutReturn } from '../../../src/features/billing/model/checkoutReturn.js';

test('checkout references are opaque and a success flag alone supplies no confirmation', () => {
  expect(readCheckoutReturn('https://example.com/?checkout=success&session_id=cs_test_123')).toEqual({ outcome: 'success', sessionId: 'cs_test_123' });
  expect(readCheckoutReturn('https://example.com/?session_id=cs_test_123')).toEqual({ outcome: 'success', sessionId: 'cs_test_123' });
  expect(readCheckoutReturn('https://example.com/?checkout=success')).toEqual({ outcome: 'success', sessionId: null });
  expect(readCheckoutReturn('https://example.com/?checkout=success&session_id=')).toEqual({ outcome: 'success', sessionId: null });
});

test('cancellation and unrelated URLs are distinguished', () => {
  expect(readCheckoutReturn('https://example.com/?checkout=cancelled')).toEqual({ outcome: 'cancelled' });
  expect(readCheckoutReturn('https://example.com/?checkout=complete')).toBeNull();
  expect(readCheckoutReturn('https://example.com/?keep=yes')).toBeNull();
});

test('consuming a return keeps unrelated query parameters and navigation fragments', () => {
  expect(withoutCheckoutReturn('https://example.com/?checkout=success&session_id=cs_test_123&keep=yes#requests')).toBe('/?keep=yes#requests');
  expect(withoutCheckoutReturn('https://example.com/?checkout=cancelled')).toBe('/');
});
