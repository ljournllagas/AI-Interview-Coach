# Content reports

A signed-in user can report a Prep Bank question, an Interview Drill, a Coding Lab challenge or a Glossary term with **Report a problem**. The app has no admin page: the owner reads the reports with this query.

Run it with a read-only connection to the database. The transaction below is also read only.

```sql
BEGIN READ ONLY;
SELECT content_type, content_id, reason, note, created_at
FROM content_reports
ORDER BY created_at DESC
LIMIT 200;
ROLLBACK;
```

- `content_id` is `{profileKey}:{questionId}` for `prep_bank`, `{profileKey}:{drillId}` for `interview_drill`, the challenge key for `coding_challenge` and the term id for `glossary_term`.
- `reason` is `wrong`, `unclear`, `out_of_date` or `broken_link`.
- `note` is free text from a user and can hold personal data. Do not copy it into an issue, a log or a chat.
- The query shows no user id. Each user has one row for each item: a second report replaces the first.
- A report stays when its item is later removed from the content.
