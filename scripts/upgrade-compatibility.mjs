import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const origin = 'http://127.0.0.1:8080';

async function waitForApi() {
  const deadline = Date.now() + 60_000;
  while (Date.now() < deadline) {
    try {
      const response = await fetch(`${origin}/api/health`, { signal: AbortSignal.timeout(2_000) });
      if (response.ok) return;
    } catch {
      // The application and database may still be starting.
    }
    await new Promise((resolve) => setTimeout(resolve, 500));
  }
  throw new Error('The isolated API did not become ready.');
}

async function sendRequest(path, { token, method = 'GET', body } = {}) {
  return fetch(`${origin}${path}`, {
    method,
    headers: {
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(body ? { 'Content-Type': 'application/json' } : {}),
    },
    ...(body ? { body: JSON.stringify(body) } : {}),
    signal: AbortSignal.timeout(10_000),
  });
}

async function request(path, { status = 200, ...options } = {}) {
  const response = await sendRequest(path, options);
  if (response.status !== status) {
    const method = options.method || 'GET';
    throw new Error(`${method} ${path}: expected HTTP ${status}, received ${response.status}`);
  }
  const body = await response.json();
  function legacyView(value) {
    if (Array.isArray(value)) return value.map(legacyView);
    if (value && typeof value === 'object' && 'priority' in value && 'status' in value) {
      if (process.argv[2] === 'verify') {
        assert.equal(value.statusId, { Open: 1, InProgress: 2, Resolved: 3 }[value.status]);
      }
      const { statusId, ...legacy } = value;
      return legacy;
    }
    return value;
  }
  return legacyView(body);
}

async function errorResponse(path, options = {}) {
  const response = await sendRequest(path, options);
  const text = await response.text();
  let body = text;
  if (text && response.headers.get('content-type')?.includes('json')) {
    body = JSON.parse(text);
    // Framework-generated trace IDs differ per request, not per API contract.
    if (body && typeof body === 'object') delete body.traceId;
  }
  return { status: response.status, body };
}

async function ticketErrors(clientToken, agentToken, ticketId) {
  const validTicket = { title: 'Test', description: 'Fictional test', category: 'General', priority: 'Medium' };
  const results = {
    unauthenticated: await errorResponse('/api/tickets'),
    missing: await errorResponse('/api/tickets/2147483647', { token: clientToken }),
    invalidTicket: await errorResponse('/api/tickets', { token: clientToken, method: 'POST', body: { ...validTicket, title: '' } }),
    agentCannotCreate: await errorResponse('/api/tickets', { token: agentToken, method: 'POST', body: validTicket }),
    clientCannotClaim: await errorResponse(`/api/tickets/${ticketId}/assign`, { token: clientToken, method: 'POST' }),
    alreadyClaimed: await errorResponse(`/api/tickets/${ticketId}/assign`, { token: agentToken, method: 'POST' }),
    invalidStatus: await errorResponse(`/api/tickets/${ticketId}/status`, { token: agentToken, method: 'PATCH', body: { status: 'Open' } }),
    clientCannotResolve: await errorResponse(`/api/tickets/${ticketId}/status`, { token: clientToken, method: 'PATCH', body: { status: 'Resolved' } }),
  };
  assert.deepStrictEqual(Object.fromEntries(Object.entries(results).map(([key, result]) => [key, result.status])), {
    unauthenticated: 401, missing: 404, invalidTicket: 400, agentCannotCreate: 403,
    clientCannotClaim: 403, alreadyClaimed: 409, invalidStatus: 400, clientCannotResolve: 403,
  });
  return results;
}

async function chatAndNotificationErrors(clientToken, agentToken, ticketId, openTicketId, notificationId) {
  const results = {
    unauthenticatedMessages: await errorResponse(`/api/tickets/${ticketId}/messages`),
    missingMessages: await errorResponse('/api/tickets/2147483647/messages', { token: clientToken }),
    missingMessageSend: await errorResponse('/api/tickets/2147483647/messages', { token: clientToken, method: 'POST', body: { content: 'Fictional message' } }),
    ownerBeforeClaim: await errorResponse(`/api/tickets/${openTicketId}/messages`, { token: clientToken }),
    agentBeforeClaim: await errorResponse(`/api/tickets/${openTicketId}/messages`, { token: agentToken }),
    sendBeforeClaim: await errorResponse(`/api/tickets/${openTicketId}/messages`, { token: clientToken, method: 'POST', body: { content: 'Fictional message' } }),
    emptyMessage: await errorResponse(`/api/tickets/${ticketId}/messages`, { token: clientToken, method: 'POST', body: { content: '   ' } }),
    oversizedMessage: await errorResponse(`/api/tickets/${ticketId}/messages`, { token: clientToken, method: 'POST', body: { content: 'x'.repeat(2001) } }),
    unauthenticatedNotifications: await errorResponse('/api/notifications'),
    otherUsersNotification: await errorResponse(`/api/notifications/${notificationId}/read`, { token: agentToken, method: 'POST' }),
    missingNotification: await errorResponse('/api/notifications/2147483647/read', { token: clientToken, method: 'POST' }),
  };
  assert.deepStrictEqual(Object.fromEntries(Object.entries(results).map(([key, result]) => [key, result.status])), {
    unauthenticatedMessages: 401, missingMessages: 404, missingMessageSend: 404,
    ownerBeforeClaim: 403, agentBeforeClaim: 403, sendBeforeClaim: 403, emptyMessage: 400, oversizedMessage: 400,
    unauthenticatedNotifications: 401, otherUsersNotification: 404, missingNotification: 404,
  });
  return results;
}

async function login(email, password) {
  const result = await request('/api/auth/login', {
    method: 'POST', body: { email, password },
  });
  return result.token;
}

async function verifyApiDocumentation() {
  const document = await request('/swagger/v1/swagger.json');
  assert.match(document.openapi, /^3\./);
  for (const [path, operation] of [
    ['/api/auth/login', 'post'], ['/api/tickets', 'get'],
    ['/api/billing/checkouts/{sessionId}', 'get'],
  ]) assert.ok(document.paths[path]?.[operation], `Missing documented operation: ${operation} ${path}`);
  const ui = await sendRequest('/swagger/index.html');
  assert.equal(ui.status, 200);
  assert.match(await ui.text(), /swagger-ui/);
  console.log('Swagger UI and the OpenAPI document are available.');
}

async function snapshot(clientToken, agentToken, ticketId) {
  const client = { token: clientToken };
  const agent = { token: agentToken };
  const clientTickets = await request('/api/tickets', client);
  const clientNotifications = await request('/api/notifications', client);
  const openTicket = clientTickets.find((ticket) => ticket.status === 'Open' && ticket.assignedToId === null);
  assert.ok(openTicket && clientNotifications[0], 'Missing seeded open ticket or client notification.');
  return {
    client: await request('/api/auth/me', client),
    agent: await request('/api/auth/me', agent),
    clientTickets,
    agentTickets: await request('/api/tickets', agent),
    ticket: await request(`/api/tickets/${ticketId}`, client),
    messages: await request(`/api/tickets/${ticketId}/messages`, client),
    clientNotifications,
    agentNotifications: await request('/api/notifications', agent),
    billing: await request('/api/billing/status', client),
    ticketErrors: await ticketErrors(clientToken, agentToken, ticketId),
    chatAndNotificationErrors: await chatAndNotificationErrors(clientToken, agentToken, ticketId, openTicket.id, clientNotifications[0].id),
  };
}

await waitForApi();
const clientToken = await login('client@example.com', 'Client123!');
const agentToken = await login('agent@example.com', 'Agent123!');

if (process.argv[2] === 'seed') {
  const ticket = await request('/api/tickets', {
    token: clientToken,
    method: 'POST',
    status: 201,
    body: { title: 'Schema compatibility check', description: 'Fictional data for the isolated upgrade check.', category: 'Technical', priority: 'High' },
  });
  await request(`/api/tickets/${ticket.id}/assign`, { token: agentToken, method: 'POST' });
  await request(`/api/tickets/${ticket.id}/messages`, {
    token: clientToken, method: 'POST', body: { content: 'A message created before the upgrade.' },
  });
  const before = await snapshot(clientToken, agentToken, ticket.id);
  assert.equal(before.ticket.status, 'InProgress');
  assert.equal(before.billing.credits, 2);
  assert.equal(before.messages.length, 1);
  assert.equal(before.clientNotifications.length, 1);
  assert.equal(before.agentNotifications.length, 1);
  // These tokens belong only to the disposable demo database and signing key.
  process.stdout.write(JSON.stringify({ before, legacyClientToken: clientToken, legacyAgentToken: agentToken }));
} else if (['verify', 'verify-legacy'].includes(process.argv[2])) {
  if (process.argv[2] === 'verify') await verifyApiDocumentation();
  const saved = JSON.parse(readFileSync(0, 'utf8') || 'null');
  assert.ok(saved?.before?.ticket?.id && saved?.legacyClientToken && saved?.legacyAgentToken, 'Missing baseline snapshot or tokens.');
  const { before, legacyClientToken, legacyAgentToken } = saved;
  const withLegacyTokens = await snapshot(legacyClientToken, legacyAgentToken, before.ticket.id);
  assert.deepStrictEqual(withLegacyTokens, before);
  const after = await snapshot(clientToken, agentToken, before.ticket.id);
  assert.deepStrictEqual(after, before);
  console.log('Existing sessions and data survived the upgrade; ticket, chat and notification responses match the baseline.');
} else {
  throw new Error('Expected seed or verify.');
}
