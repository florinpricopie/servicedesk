type Operations = {
  create: () => Promise<{ id: number } | null>;
  isCurrent: () => boolean;
  navigationIsCurrent: () => boolean;
  showCreatedTicket: (id: number) => void;
  refreshCredits: () => Promise<void>;
};

export async function createRequest(ops: Operations) {
  const created = await ops.create();
  if (!created || !ops.isCurrent()) return;
  if (ops.navigationIsCurrent()) ops.showCreatedTicket(created.id);
  // A later navigation cancels the redirect, but the credit was still spent.
  void ops.refreshCredits().catch(() => {});
}
