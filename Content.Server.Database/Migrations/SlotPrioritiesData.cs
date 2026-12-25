// QB - Data transfer for the PostgreSQL and SQLite SlotPriorities migrations.
namespace Content.Server.Database.Migrations;

internal static class SlotPrioritiesData
{
    // Keep the previously selected character active. Repair stale slot references first.
    public const string SelectProfile = """
        UPDATE preference
        SET selected_character_slot = (
            SELECT MIN(p.slot) FROM profile AS p
            WHERE p.preference_id = preference.preference_id
        )
        WHERE EXISTS (
            SELECT 1 FROM profile AS p WHERE p.preference_id = preference.preference_id
        ) AND NOT EXISTS (
            SELECT 1 FROM profile AS p
            WHERE p.preference_id = preference.preference_id AND p.slot = preference.selected_character_slot
        );

        UPDATE profile SET enabled = TRUE
        WHERE EXISTS (
            SELECT 1 FROM preference AS pref
            WHERE pref.preference_id = profile.preference_id AND pref.selected_character_slot = profile.slot
        );
        """;

    // Low, Medium and High are stored as 1, 2 and 3. Other slots retain their job rows.
    public const string CopyToAccount = """
        INSERT INTO job_preference (preference_id, job_name, priority)
        SELECT p.preference_id, j.job_name, j.priority
        FROM profile AS p
        JOIN job AS j ON j.profile_id = p.profile_id
        WHERE p.enabled AND j.priority BETWEEN 1 AND 3;
        """;

    // A downgrade can recover only the current account priority for each character's jobs.
    public const string CopyToProfiles = """
        UPDATE job SET priority = COALESCE((
            SELECT jp.priority
            FROM profile AS p
            JOIN job_preference AS jp ON jp.preference_id = p.preference_id
            WHERE p.profile_id = job.profile_id AND jp.job_name = job.job_name
        ), 0);
        """;
}
