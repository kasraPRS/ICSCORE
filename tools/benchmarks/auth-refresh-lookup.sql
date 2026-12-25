\set token_number random(1, 100000)
SELECT
    "AuthSessionId",
    "FamilyId",
    "UserId",
    "TokenVersion",
    "ExpiresAtUtc",
    "RotatedAtUtc",
    "RevokedAtUtc"
FROM "AuthSessions"
WHERE "RefreshTokenHash" =
    md5('benchmark-auth-a-' || :token_number::text) ||
    md5('benchmark-auth-b-' || :token_number::text);
