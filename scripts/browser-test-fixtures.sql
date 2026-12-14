-- Apply after the .NET API has seeded its demo accounts in the disposable browser test database.
-- Each scenario owns its participants, inboxes, conversations and credit balance.
\set ON_ERROR_STOP on
BEGIN;
WITH participants AS (
    INSERT INTO "Users" ("Name", "Email", "PasswordHash", "Role", "SupportCredits")
    SELECT demo."Name", scenario || '-' || lower(demo."Role") || '@example.invalid',
           demo."PasswordHash", demo."Role", 3
    FROM "Users" demo
    CROSS JOIN (VALUES ('reconnect'), ('latejoin'), ('workflow')) AS scenarios(scenario)
    WHERE demo."Email" IN ('client@example.com', 'agent@example.com')
    RETURNING "Id", "Role", split_part("Email", '-', 1) AS scenario
)
INSERT INTO "Tickets" ("Title", "Description", "Category", "Priority", "StatusId", "CreatedAt", "CreatedById", "AssignedToId")
SELECT client.scenario || ' ' || ticket.title, 'Browser test request', 'General', 'Medium',
       ticket.status, now(), client."Id", CASE WHEN ticket.status = 2 THEN agent."Id" END
FROM participants client JOIN participants agent USING (scenario)
CROSS JOIN (VALUES ('conversation', 2), ('unassigned', 1)) AS ticket(title, status)
WHERE client."Role" = 'Client' AND agent."Role" = 'Agent'
  AND (client.scenario <> 'workflow' OR ticket.status = 2);
COMMIT;
