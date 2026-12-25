#!/usr/bin/env bash
set +u
duration=900
start=$(date +%s)
end=$((start+duration))
samples="test-results/redis-e2e-20260703/phase14-stress-samples.tsv"
summary="test-results/redis-e2e-20260703/phase14-stress-summary.txt"
printf 'elapsed_s\tapi_rss_kb\tapi_cpu\tredis_memory_bytes\tclients\tops_sec\tkeys\tprobe_ms\tprobe_http\n' > "$samples"
redis-cli INFO all > test-results/redis-e2e-20260703/stress-redis-before.txt
failures=0
requests=0
next_sample=$start

while (( $(date +%s) < end )); do
  for path in categories baskets products baskets/1 products/1; do
    safe_path=$(echo "$path" | tr '/' '_')
    f="/tmp/stress-ab-${safe_path}.txt"
    ab -l -k -n 1000 -c 50 "http://127.0.0.1:5224/api/catalog/$path" > "$f" 2>&1
    failed=$(awk -F': *' '/Failed requests/{print $2+0}' "$f")
    complete=$(awk -F': *' '/Complete requests/{print $2+0}' "$f")
    failures=$((failures+failed))
    requests=$((requests+complete))
  done

  now=$(date +%s)
  if (( now >= next_sample )); then
    pid=$(lsof -tiTCP:5224 -sTCP:LISTEN | head -1)
    rss=$(ps -p "$pid" -o rss= | tr -d ' ')
    cpu=$(ps -p "$pid" -o %cpu= | tr -d ' ')
    memory=$(redis-cli INFO memory | awk -F: '/^used_memory:/{gsub("\\r","",$2);print $2}')
    clients=$(redis-cli INFO clients | awk -F: '/^connected_clients:/{gsub("\\r","",$2);print $2}')
    ops=$(redis-cli INFO stats | awk -F: '/^instantaneous_ops_per_sec:/{gsub("\\r","",$2);print $2}')
    keys=$(redis-cli DBSIZE)
    probe=$(curl -sS -o /dev/null -w '%{time_total}\t%{http_code}' http://127.0.0.1:5224/api/catalog/categories)
    probe_s=${probe%$'\t'*}; probe_http=${probe#*$'\t'}
    probe_ms=$(awk -v s="$probe_s" 'BEGIN{printf "%.3f",s*1000}')
    printf '%s\t%s\t%s\t%s\t%s\t%s\t%s\t%s\t%s\n' "$((now-start))" "$rss" "$cpu" "$memory" "$clients" "$ops" "$keys" "$probe_ms" "$probe_http" | tee -a "$samples"
    next_sample=$((next_sample+30))
  fi
done

redis-cli INFO all > test-results/redis-e2e-20260703/stress-redis-after.txt
{
  echo "duration_seconds=$(( $(date +%s)-start ))"
  echo "completed_requests=$requests"
  echo "failed_requests=$failures"
  echo "api_alive=$(curl -sS -o /dev/null -w '%{http_code}' http://127.0.0.1:5224/api/catalog/categories)"
  echo "redis=$(redis-cli PING)"
} | tee "$summary"
