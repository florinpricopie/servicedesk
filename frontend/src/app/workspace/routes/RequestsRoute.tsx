import { useWorkspacePage } from '../useWorkspacePage';
import { BillingBanner } from '../../../features/billing';
import { TicketListPage } from '../../../features/tickets';

export function RequestsRoute() {
  const { user, modules, navigation, flows } = useWorkspacePage();
  const { tickets, loading, creating } = modules.tickets;
  const { status, checkoutBusy, confirmationPending } = modules.billing;
  const { query, filter, priority, setQuery, setFilter, setPriority } = modules.filters;
  // Checkout leaves the app, so let an in-flight request creation finish first.
  const checkoutDisabled = creating || checkoutBusy || confirmationPending;
  return (
    <TicketListPage
      role={user.role}
      tickets={tickets}
      loading={loading}
      query={query}
      filter={filter}
      priority={priority}
      onPriorityChange={setPriority}
      onQueryChange={setQuery}
      onFilterChange={setFilter}
      onNewRequest={navigation.openCreate}
      onOpenRequest={navigation.openTicket}
      onOpenRequestWithKeyboard={navigation.showTicket}
      billingBanner={user.role === 'Client' && status && <BillingBanner
        status={status} checkoutDisabled={checkoutDisabled} onCheckout={() => void flows.startCheckout()}
      />}
    />
  );
}
