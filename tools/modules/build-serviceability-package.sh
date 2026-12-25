#!/usr/bin/env bash
set -euo pipefail

# Creates a testable, signed serviceability module package.  Private keys are supplied
# out-of-band and never copied into the archive or repository.
if [[ $# -ne 5 ]]; then
  echo "usage: $0 <version> <release-key-pem> <provenance-key-pem> <output-zip> <expires-at-rfc3339>" >&2
  exit 64
fi

version="$1"; release_key="$2"; provenance_key="$3"; output="$4"; expires_at="$5"
module_id="serviceability"; publisher="icscore-local-test"; signing_key_id="icscore-local-release-1"
provenance_key_id="icscore-local-provenance-1"; source_repo="icscore-webserver"; source_revision="local-test"
builder="icscore-local-builder"; workflow="serviceability-package-v1"; migration_digest="sha256:$(printf 'none' | shasum -a 256 | awk '{print $1}')"
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT

cat > "$work/serviceability.json" <<JSON
{"moduleId":"serviceability","version":"$version","contract":"serviceability-local-v1","storage":"local-runtime"}
JSON
payload_digest="sha256:$(shasum -a 256 "$work/serviceability.json" | awk '{print $1}')"
expires_unix="$(date -u -j -f '%Y-%m-%dT%H:%M:%SZ' "$expires_at" '+%s' 2>/dev/null || date -u -d "$expires_at" '+%s')"
manifest_payload="$module_id
$version
$payload_digest
zip
$signing_key_id
$expires_unix
$migration_digest
https://artifacts.icsco.local/$module_id/$version/provenance.json"
printf '%s' "$manifest_payload" > "$work/manifest.payload"
openssl dgst -sha256 -sign "$release_key" -out "$work/manifest.sig" "$work/manifest.payload"
manifest_signature="$(base64 < "$work/manifest.sig" | tr -d '\n')"
built_at="$(date -u '+%Y-%m-%dT%H:%M:%SZ')"; built_unix="$(date -u -j -f '%Y-%m-%dT%H:%M:%SZ' "$built_at" '+%s' 2>/dev/null || date -u -d "$built_at" '+%s')"
provenance_payload="$payload_digest
$source_repo
$source_revision
$builder
$workflow
$built_unix
$module_id
$version"
printf '%s' "$provenance_payload" > "$work/provenance.payload"
openssl dgst -sha256 -sign "$provenance_key" -out "$work/provenance.sig" "$work/provenance.payload"
provenance_signature="$(base64 < "$work/provenance.sig" | tr -d '\n')"
cat > "$work/module.manifest.json" <<JSON
{"schemaVersion":1,"moduleId":"$module_id","version":"$version","artifactDigest":"$payload_digest","artifactType":"zip","compatibilityRange":"1.*","minimumInstallerVersion":"1.0","requestedCapabilities":[],"databaseScope":"none","runtimeProfile":"dotnet-module-v1","networkPolicyId":"gateway-only-no-egress","migrationPlanId":"none","migrationPlanDigest":"$migration_digest","provenanceUri":"https://artifacts.icsco.local/$module_id/$version/provenance.json","signingKeyId":"$signing_key_id","expiresAt":"$expires_at","packageFormatVersion":1,"publisher":"$publisher","signatures":[{"keyId":"$signing_key_id","valueBase64":"$manifest_signature"}]}
JSON
cat > "$work/provenance.json" <<JSON
{"artifactDigest":"$payload_digest","sourceRepository":"$source_repo","sourceRevision":"$source_revision","builderIdentity":"$builder","workflowIdentity":"$workflow","buildTimestamp":"$built_at","moduleId":"$module_id","version":"$version","signatureKeyId":"$provenance_key_id","signatureBase64":"$provenance_signature"}
JSON
mkdir -p "$(dirname "$output")"
output="$(cd "$(dirname "$output")" && pwd)/$(basename "$output")"
(cd "$work" && zip -q -X "$output" module.manifest.json provenance.json serviceability.json)
echo "package=$output"
echo "archiveSha256=$(shasum -a 256 "$output" | awk '{print $1}')"
echo "payloadDigest=$payload_digest"
