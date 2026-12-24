# Leaderboard name reports

Other users report a Leaderboard Name with **Report name** on the player card. When 3 different users report the same name (letter case ignored), the server replaces it with a generated name and blocks the reported choice. The app has no admin dashboard: the owner reads the reports with this query.

Run it read-only against the database, for example in the Neon SQL editor.

```sql
SELECT r.reported_name, m.public_id, count(*) AS reporters, max(r.created_at) AS last_report
FROM leaderboard_name_reports r
JOIN leaderboard_members m ON m.user_id = r.reported_user_id
GROUP BY r.reported_name, m.public_id
ORDER BY last_report DESC;
```

- `reported_name` can be a person's Google name or email address. Do not copy it into an issue, a log or a chat.
- `reporters` counts each spelling on its own, so two spellings that differ in case show as two rows.
- A member with 3 or more reporters was already renamed. A lower number needs no action.
