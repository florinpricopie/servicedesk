# 006 · Choose state ownership by lifetime and update order

An inbox refresh starts. A live notification arrives and the user marks it as read. Then the older HTTP response arrives. Replacing the inbox with that response could undo both changes.

## Decision

The [notification reducer](../../frontend/src/features/notifications/state/notificationsSlice.ts) records changes during a refresh and replays them in order over the response. Signing out invalidates the pending refresh. The [inbox tests](../../frontend/tests/unit/notifications/notificationsSlice.spec.ts) cover both cases.

Other values have different lifetimes. Start with the smallest owner that can handle every update.

| Value | Owner | Reason |
| --- | --- | --- |
| Selected ticket | [React Router](../../frontend/src/app/workspace/useWorkspaceNavigation.ts) | A link or Back navigation should restore the selection. |
| Chat draft | [Conversation hook](../../frontend/src/features/chat/state/useConversation.ts) | The draft survives navigation and clears on session reset. |
| Credit balance | [TanStack Query](../../frontend/src/features/billing/state/useBilling.ts) | The session can refresh the balance as a single value. |
| Ticket list and detail | [Request coordinator](../../frontend/src/features/tickets/state/ticketRequestCoordinator.ts) | Writes and live events can arrive while a read is pending. |
| Inbox and unread count | Redux Toolkit | The header and inbox need the same view of live and local changes. |

## Trade-off

A contributor needs to know which owner handles a change. For a new live update, test what happens if a read finishes late, the user navigates away or the session ends. The [ticket coordinator tests](../../frontend/tests/unit/tickets/ticketRequestCoordinator.spec.ts) show how to control response order.
