---
description: Write the implementation plan for one MASTER_PLAN step and wait for approval
argument-hint: <step number, e.g. 3.4>
---

Write the implementation plan for step $ARGUMENTS. Do not change any file yet.

1. Read step $ARGUMENTS in `docs/MASTER_PLAN.md`, its row in `docs/PROGRESS.md`, and the `docs/SYLABUS_CHECKLIST.md` sections it names. Check that every step it depends on is `done`; if not, stop and say which.
2. Read only the code the step touches.
3. Reply with:
   - Scope: what is in this step and what is explicitly left for later steps.
   - Files to add or change, grouped by project.
   - Entities, migrations (only if unavoidable), endpoints with route, role and request/response DTO names, SignalR or RabbitMQ messages.
   - Screens and widgets, with the validation messages (Bosnian) and confirmation dialogs.
   - Tests to add.
   - Verification commands for the definition of done.
   - For each item of the named checklist sections: how the step will satisfy it, or why it is not applicable.
   - Questions, if anything in the plan is unclear or seems missing. Do not invent features.
4. Set the step to `in progress` in `docs/PROGRESS.md` only after Benjamin approves, then implement.
