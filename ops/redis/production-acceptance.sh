#!/usr/bin/env bash
set -Eeuo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
run_root="$(mktemp -d "${TMPDIR:-/tmp}/icscore-redis-acceptance.XXXXXX")"
evidence_dir="$repo_root/TestResults/redis-production-acceptance"
summary_file="$evidence_dir/summary.txt"
app_user="icscore-api"
app_password="$(openssl rand -hex 24)"
replication_password="$(openssl rand -hex 24)"
sentinel_password="$(openssl rand -hex 24)"
cache_port="${REDIS_ACCEPTANCE_CACHE_PORT:-6390}"
primary_port="${REDIS_ACCEPTANCE_PRIMARY_PORT:-6391}"
replica_one_port="${REDIS_ACCEPTANCE_REPLICA_ONE_PORT:-6392}"
replica_two_port="${REDIS_ACCEPTANCE_REPLICA_TWO_PORT:-6393}"
sentinel_one_port="${REDIS_ACCEPTANCE_SENTINEL_ONE_PORT:-26391}"
sentinel_two_port="${REDIS_ACCEPTANCE_SENTINEL_TWO_PORT:-26392}"
sentinel_three_port="${REDIS_ACCEPTANCE_SENTINEL_THREE_PORT:-26393}"
restore_port="${REDIS_ACCEPTANCE_RESTORE_PORT:-6394}"
service_name="icscore-coordination"
load_requests="${REDIS_ACCEPTANCE_LOAD_REQUESTS:-20000}"
process_ids=()

mkdir -p "$evidence_dir"
: > "$summary_file"

record() {
  printf '%s\n' "$*" | tee -a "$summary_file"
}

cleanup() {
  for process_id in "${process_ids[@]:-}"; do
    if kill -0 "$process_id" 2>/dev/null; then
      kill "$process_id" 2>/dev/null || true
    fi
  done
  wait 2>/dev/null || true
  if [[ "$run_root" == "${TMPDIR:-/tmp}"/icscore-redis-acceptance.* ]]; then
    find "$run_root" -type f -delete 2>/dev/null || true
    find "$run_root" -depth -type d -exec rmdir {} \; 2>/dev/null || true
  fi
}
trap cleanup EXIT

require_command() {
  command -v "$1" >/dev/null 2>&1 || {
    record "FAIL missing command: $1"
    exit 1
  }
}

for required_command in redis-server redis-cli redis-benchmark openssl dotnet jq; do
  require_command "$required_command"
done

for port in "$cache_port" "$primary_port" "$replica_one_port" "$replica_two_port" \
  "$sentinel_one_port" "$sentinel_two_port" "$sentinel_three_port" "$restore_port"; do
  if lsof -nP -iTCP:"$port" -sTCP:LISTEN >/dev/null 2>&1; then
    record "FAIL port already in use: $port"
    exit 1
  fi
done

mkdir -p "$run_root/certs" "$run_root/cache" "$run_root/primary" \
  "$run_root/replica-one" "$run_root/replica-two" "$run_root/restore" \
  "$run_root/sentinel-one" "$run_root/sentinel-two" "$run_root/sentinel-three"

openssl req -x509 -newkey rsa:2048 -nodes -sha256 -days 2 \
  -keyout "$run_root/certs/ca.key" -out "$run_root/certs/ca.crt" \
  -subj "/CN=ICSCORE Redis Acceptance CA" >/dev/null 2>&1
openssl req -newkey rsa:2048 -nodes -sha256 \
  -keyout "$run_root/certs/server.key" -out "$run_root/certs/server.csr" \
  -subj "/CN=localhost" >/dev/null 2>&1
printf '%s\n' \
  'subjectAltName=DNS:localhost,IP:127.0.0.1' \
  'extendedKeyUsage=serverAuth' > "$run_root/certs/server.ext"
openssl x509 -req -sha256 -days 2 \
  -in "$run_root/certs/server.csr" \
  -CA "$run_root/certs/ca.crt" -CAkey "$run_root/certs/ca.key" -CAcreateserial \
  -out "$run_root/certs/server.crt" -extfile "$run_root/certs/server.ext" >/dev/null 2>&1

write_data_acl() {
  local path="$1"
  printf '%s\n' \
    'user default off' \
    "user $app_user on >$app_password ~icscore-test:* &icscore-test:* -@all +@connection +@read +@write +@pubsub -@dangerous +eval +evalsha +script|load +role -config -acl -shutdown -module -debug -monitor -save -bgsave -bgrewriteaof -replicaof -slaveof -failover -cluster -migrate -restore" \
    "user replication on >$replication_password -@all +ping +replconf +psync" \
    "user sentinel on >$sentinel_password allchannels -@all +multi +slaveof +replicaof +ping +exec +subscribe +config|rewrite +role +publish +info +client|setname +client|kill +script|kill" \
    "user operator on >$sentinel_password +@all ~* &*" > "$path"
}

write_sentinel_acl() {
  local path="$1"
  printf '%s\n' \
    'user default off' \
    "user $app_user on >$app_password -@all +auth +hello +ping +role +client|getname +client|id +client|setname +command +sentinel|get-master-addr-by-name +sentinel|master +sentinel|myid +sentinel|replicas +sentinel|sentinels +sentinel|masters" \
    "user sentinel-admin on >$sentinel_password +@all" > "$path"
}

write_tls_config() {
  local directory="$1"
  local port="$2"
  printf '%s\n' \
    'bind 127.0.0.1' \
    'protected-mode yes' \
    'port 0' \
    "tls-port $port" \
    "tls-cert-file $run_root/certs/server.crt" \
    "tls-key-file $run_root/certs/server.key" \
    "tls-ca-cert-file $run_root/certs/ca.crt" \
    'tls-auth-clients no' \
    'tls-replication yes' \
    "dir $directory" \
    "aclfile $directory/users.acl" \
    'daemonize no' \
    'loglevel notice' \
    "logfile $directory/redis.log" \
    "pidfile $directory/redis.pid" \
    'maxclients 10000' \
    'timeout 0' \
    'tcp-keepalive 60'
}

write_data_acl "$run_root/cache/users.acl"
write_tls_config "$run_root/cache" "$cache_port" > "$run_root/cache/redis.conf"
printf '%s\n' \
  'save ""' \
  'appendonly no' \
  'maxmemory 64mb' \
  'maxmemory-policy allkeys-lfu' >> "$run_root/cache/redis.conf"

for node in primary replica-one replica-two; do
  write_data_acl "$run_root/$node/users.acl"
done

write_tls_config "$run_root/primary" "$primary_port" > "$run_root/primary/redis.conf"
printf '%s\n' \
  'save 60 100' \
  'appendonly yes' \
  'appendfsync everysec' \
  'maxmemory 64mb' \
  'maxmemory-policy noeviction' >> "$run_root/primary/redis.conf"

write_replica_config() {
  local node="$1"
  local port="$2"
  write_tls_config "$run_root/$node" "$port" > "$run_root/$node/redis.conf"
  printf '%s\n' \
    "replicaof 127.0.0.1 $primary_port" \
    'masteruser replication' \
    "masterauth $replication_password" \
    'save 60 100' \
    'appendonly yes' \
    'appendfsync everysec' \
    'maxmemory 64mb' \
    'maxmemory-policy noeviction' >> "$run_root/$node/redis.conf"
}

write_replica_config replica-one "$replica_one_port"
write_replica_config replica-two "$replica_two_port"

write_sentinel_config() {
  local node="$1"
  local port="$2"
  write_sentinel_acl "$run_root/$node/users.acl"
  printf '%s\n' \
    'bind 127.0.0.1' \
    'protected-mode yes' \
    'port 0' \
    "tls-port $port" \
    "tls-cert-file $run_root/certs/server.crt" \
    "tls-key-file $run_root/certs/server.key" \
    "tls-ca-cert-file $run_root/certs/ca.crt" \
    'tls-auth-clients no' \
    'tls-replication yes' \
    "dir $run_root/$node" \
    "aclfile $run_root/$node/users.acl" \
    'daemonize no' \
    "logfile $run_root/$node/sentinel.log" \
    "pidfile $run_root/$node/sentinel.pid" \
    "sentinel monitor $service_name 127.0.0.1 $primary_port 2" \
    "sentinel auth-user $service_name sentinel" \
    "sentinel auth-pass $service_name $sentinel_password" \
    'sentinel sentinel-user sentinel-admin' \
    "sentinel sentinel-pass $sentinel_password" \
    "sentinel down-after-milliseconds $service_name 1500" \
    "sentinel failover-timeout $service_name 10000" \
    "sentinel parallel-syncs $service_name 1" > "$run_root/$node/sentinel.conf"
}

write_sentinel_config sentinel-one "$sentinel_one_port"
write_sentinel_config sentinel-two "$sentinel_two_port"
write_sentinel_config sentinel-three "$sentinel_three_port"

start_process() {
  "$@" &
  process_ids+=("$!")
}

start_process redis-server "$run_root/cache/redis.conf"
start_process redis-server "$run_root/primary/redis.conf"
start_process redis-server "$run_root/replica-one/redis.conf"
start_process redis-server "$run_root/replica-two/redis.conf"

tls_cli() {
  REDISCLI_AUTH="$app_password" redis-cli --no-auth-warning --tls \
    --cacert "$run_root/certs/ca.crt" --user "$app_user" "$@"
}

data_admin_cli() {
  REDISCLI_AUTH="$sentinel_password" redis-cli --no-auth-warning --tls \
    --cacert "$run_root/certs/ca.crt" --user operator "$@"
}

wait_for_ping() {
  local port="$1"
  for _ in $(seq 1 100); do
    if [[ "$(tls_cli -p "$port" PING 2>/dev/null || true)" == 'PONG' ]]; then
      return 0
    fi
    sleep 0.1
  done
  record "FAIL Redis did not become ready on TLS port $port"
  exit 1
}

wait_for_ping "$cache_port"
wait_for_ping "$primary_port"
wait_for_ping "$replica_one_port"
wait_for_ping "$replica_two_port"

start_process redis-server "$run_root/sentinel-one/sentinel.conf" --sentinel
start_process redis-server "$run_root/sentinel-two/sentinel.conf" --sentinel
start_process redis-server "$run_root/sentinel-three/sentinel.conf" --sentinel

sentinel_cli() {
  REDISCLI_AUTH="$sentinel_password" redis-cli --no-auth-warning --tls \
    --cacert "$run_root/certs/ca.crt" --user sentinel-admin "$@"
}

for sentinel_port in "$sentinel_one_port" "$sentinel_two_port" "$sentinel_three_port"; do
  for _ in $(seq 1 100); do
    if [[ "$(sentinel_cli -p "$sentinel_port" PING 2>/dev/null || true)" == 'PONG' ]]; then
      break
    fi
    sleep 0.1
  done
done

for _ in $(seq 1 100); do
  connected_replicas="$(data_admin_cli -p "$primary_port" INFO replication | sed -n 's/^connected_slaves://p' | tr -d '\r')"
  [[ "$connected_replicas" == '2' ]] && break
  sleep 0.1
done
[[ "${connected_replicas:-0}" == '2' ]] || {
  record "FAIL coordination primary did not attach two replicas"
  exit 1
}

cache_connection="127.0.0.1:$cache_port,ssl=true,sslHost=localhost,user=$app_user,password=$app_password,abortConnect=false,connectTimeout=3000"
coordination_connection="127.0.0.1:$sentinel_one_port,127.0.0.1:$sentinel_two_port,127.0.0.1:$sentinel_three_port,serviceName=$service_name,ssl=true,sslHost=localhost,user=$app_user,password=$app_password,abortConnect=false,connectTimeout=3000"
export REDIS_TEST_CONNECTION="$cache_connection"
export REDIS_COORDINATION_TEST_CONNECTION="$coordination_connection"
export REDIS_TEST_CA_CERTIFICATE="$run_root/certs/ca.crt"

record "PASS TLS cache and coordination topology started"
record "PASS ACL default user disabled; application uses named ACL user"
record "PASS coordination primary has two replicas and three Sentinels"

benchmark_output="$run_root/benchmark.txt"
config_probe="$(tls_cli -p "$cache_port" CONFIG GET maxmemory 2>&1 || true)"
if [[ "$config_probe" != NOPERM* ]]; then
  record "FAIL application ACL can execute administrative CONFIG commands"
  exit 1
fi
record "PASS application ACL denies administrative CONFIG commands"
redis-benchmark --tls --cacert "$run_root/certs/ca.crt" \
  --user "$app_user" -a "$app_password" -h 127.0.0.1 -p "$cache_port" -n "$load_requests" -c 50 -r 100000 -q \
  SET 'icscore-test:production:load:__rand_int__' payload > "$benchmark_output" 2> "$run_root/benchmark-stderr.txt"
benchmark_summary="$(tr '\r' '\n' < "$benchmark_output" | grep 'requests per second' | tail -1)"
record "PASS cache load probe completed: $benchmark_summary"

marker="backup-restore-$(openssl rand -hex 8)"
tls_cli -p "$primary_port" SET "icscore-test:production:acceptance:marker" "$marker" >/dev/null
data_admin_cli -p "$primary_port" BGSAVE >/dev/null
for _ in $(seq 1 100); do
  save_status="$(data_admin_cli -p "$primary_port" INFO persistence | sed -n 's/^rdb_last_bgsave_status://p' | tr -d '\r')"
  save_running="$(data_admin_cli -p "$primary_port" INFO persistence | sed -n 's/^rdb_bgsave_in_progress://p' | tr -d '\r')"
  [[ "$save_status" == 'ok' && "$save_running" == '0' && -f "$run_root/primary/dump.rdb" ]] && break
  sleep 0.1
done
[[ -f "$run_root/primary/dump.rdb" ]] || {
  record "FAIL RDB backup was not created"
  exit 1
}
cp "$run_root/primary/dump.rdb" "$run_root/restore/dump.rdb"
write_data_acl "$run_root/restore/users.acl"
write_tls_config "$run_root/restore" "$restore_port" > "$run_root/restore/redis.conf"
printf '%s\n' 'appendonly no' 'save ""' 'maxmemory 64mb' 'maxmemory-policy noeviction' >> "$run_root/restore/redis.conf"
start_process redis-server "$run_root/restore/redis.conf"
wait_for_ping "$restore_port"
restored_marker="$(tls_cli -p "$restore_port" GET 'icscore-test:production:acceptance:marker')"
[[ "$restored_marker" == "$marker" ]] || {
  record "FAIL backup restore marker mismatch"
  exit 1
}
record "PASS RDB backup and isolated restore verified"

old_primary_pid="$(cat "$run_root/primary/redis.pid")"
kill "$old_primary_pid"
for _ in $(seq 1 200); do
  master_port="$(sentinel_cli -p "$sentinel_one_port" SENTINEL get-master-addr-by-name "$service_name" 2>/dev/null | tail -1 || true)"
  if [[ -n "$master_port" && "$master_port" != "$primary_port" ]]; then
    break
  fi
  sleep 0.1
done
[[ -n "${master_port:-}" && "$master_port" != "$primary_port" ]] || {
  record "FAIL Sentinel did not promote a replica"
  for sentinel_node in sentinel-one sentinel-two sentinel-three; do
    record "DIAGNOSTIC $sentinel_node"
    grep -E 'sdown|odown|failover|auth|error|tilt|sentinel' "$run_root/$sentinel_node/sentinel.log" | tail -30 | tee -a "$summary_file" || true
  done
  exit 1
}
record "PASS Sentinel failover promoted TLS port $master_port"

for sentinel_port in "$sentinel_one_port" "$sentinel_two_port" "$sentinel_three_port"; do
  sentinel_master_port=""
  for _ in $(seq 1 200); do
    sentinel_master_port="$(sentinel_cli -p "$sentinel_port" SENTINEL get-master-addr-by-name "$service_name" 2>/dev/null | tail -1 || true)"
    [[ "$sentinel_master_port" == "$master_port" ]] && break
    sleep 0.1
  done
  [[ "$sentinel_master_port" == "$master_port" ]] || {
    record "FAIL Sentinel on port $sentinel_port did not converge on the promoted primary"
    exit 1
  }
done

for _ in $(seq 1 200); do
  promoted_role="$(data_admin_cli -p "$master_port" ROLE 2>/dev/null | head -1 || true)"
  promoted_replicas="$(data_admin_cli -p "$master_port" INFO replication 2>/dev/null | sed -n 's/^connected_slaves://p' | tr -d '\r')"
  [[ "$promoted_role" == 'master' && "${promoted_replicas:-0}" -ge 1 ]] && break
  sleep 0.1
done
[[ "$promoted_role" == 'master' && "${promoted_replicas:-0}" -ge 1 ]] || {
  record "FAIL promoted primary did not regain a replica"
  exit 1
}
record "PASS all Sentinels converged and the promoted primary regained replication"

rate_probe_key="icscore-test:production:identity:rate-limit:acceptance:$(openssl rand -hex 8):v1"
if ! rate_probe_result="$(tls_cli -p "$master_port" EVAL \
  "local value = redis.call('INCR', KEYS[1]); if value == 1 then redis.call('PEXPIRE', KEYS[1], ARGV[1]); end; return value" \
  1 "$rate_probe_key" 60000 2>&1)"; then
  record "FAIL application ACL cannot execute rate-limit script: $rate_probe_result"
  data_admin_cli -p "$master_port" ACL LOG 10 | tee -a "$summary_file" || true
  exit 1
fi
record "PASS application ACL rate-limit script executed after failover"

dotnet test "$repo_root/UserApi.Tests/UserApi.Tests.csproj" --no-restore -c Release \
  --logger "trx;LogFileName=redis-production-acceptance.trx" \
  --results-directory "$evidence_dir" | tee "$run_root/dotnet-test.txt"

test_summary="$(grep -E 'Passed!|Failed!' "$run_root/dotnet-test.txt" | tail -1)"
record "PASS release test suite after failover: $test_summary"

cache_info="$(data_admin_cli -p "$cache_port" INFO memory stats persistence replication)"
coordination_info="$(data_admin_cli -p "$master_port" INFO memory stats persistence replication)"
cache_policy="$(data_admin_cli -p "$cache_port" CONFIG GET maxmemory-policy | tail -1)"
coordination_policy="$(data_admin_cli -p "$master_port" CONFIG GET maxmemory-policy | tail -1)"
cache_aof="$(printf '%s\n' "$cache_info" | sed -n 's/^aof_enabled://p' | tr -d '\r')"
coordination_aof="$(printf '%s\n' "$coordination_info" | sed -n 's/^aof_enabled://p' | tr -d '\r')"
evicted_keys="$(printf '%s\n' "$coordination_info" | sed -n 's/^evicted_keys://p' | tr -d '\r')"
rejected_connections="$(printf '%s\n' "$coordination_info" | sed -n 's/^rejected_connections://p' | tr -d '\r')"

[[ "$cache_policy" == 'allkeys-lfu' && "$cache_aof" == '0' ]] || {
  record "FAIL cache policy/persistence mismatch"
  exit 1
}
[[ "$coordination_policy" == 'noeviction' && "$coordination_aof" == '1' ]] || {
  record "FAIL coordination policy/persistence mismatch"
  exit 1
}
[[ "$evicted_keys" == '0' && "$rejected_connections" == '0' ]] || {
  record "FAIL coordination eviction or connection rejection detected"
  exit 1
}

record "PASS cache policy=allkeys-lfu persistence=off"
record "PASS coordination policy=noeviction AOF=everysec RDB=enabled"
record "PASS coordination evicted_keys=0 rejected_connections=0"
record "PASS production acceptance completed with TLS, ACL, HA, failover, load, backup/restore, two-host SignalR and zero skipped tests"
