#!/usr/bin/env bash
set -euo pipefail

benchmark_host="${ICSCORE_BENCHMARK_HOST:-127.0.0.1}"
benchmark_port="${ICSCORE_BENCHMARK_PORT:-5433}"
benchmark_user="${ICSCORE_BENCHMARK_USER:-${USER}}"
benchmark_database="${ICSCORE_BENCHMARK_DATABASE:-ICSCOREFinanceBenchmark}"
benchmark_seconds="${ICSCORE_BENCHMARK_SECONDS:-8}"
benchmark_clients="${ICSCORE_BENCHMARK_CLIENTS:-16}"
benchmark_threads="${ICSCORE_BENCHMARK_THREADS:-4}"
script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
benchmark_tmp_dir="$(mktemp -d /tmp/icscore-finance-benchmark.XXXXXX)"

if [[ "${benchmark_database}" != "ICSCOREFinanceBenchmark" ]]; then
    echo "Refusing benchmark against '${benchmark_database}'. Expected ICSCOREFinanceBenchmark." >&2
    exit 1
fi

if [[ "${1:-}" != "--skip-prepare" ]]; then
    psql \
        -h "${benchmark_host}" \
        -p "${benchmark_port}" \
        -U "${benchmark_user}" \
        -d "${benchmark_database}" \
        -f "${script_dir}/prepare-finance-benchmark.sql"
fi

run_query_benchmark() {
    local benchmark_name="$1"
    local benchmark_script="$2"
    local log_prefix="${benchmark_tmp_dir}/${benchmark_name}-"
    local summary_file="${benchmark_tmp_dir}/summary-${benchmark_name}.log"

    pgbench \
        -h "${benchmark_host}" \
        -p "${benchmark_port}" \
        -U "${benchmark_user}" \
        -d "${benchmark_database}" \
        -M prepared \
        -n \
        -c "${benchmark_clients}" \
        -j "${benchmark_threads}" \
        -T "${benchmark_seconds}" \
        -f "${benchmark_script}" \
        -l \
        --log-prefix="${log_prefix}" \
        >"${summary_file}"

    local percentiles
    percentiles="$(
        awk '{ print $3 }' "${log_prefix}"* \
        | sort -n \
        | awk '
            { latency[NR] = $1 }
            END {
                samples = NR
                p50 = latency[int((samples * 50 + 99) / 100)] / 1000
                p95 = latency[int((samples * 95 + 99) / 100)] / 1000
                p99 = latency[int((samples * 99 + 99) / 100)] / 1000
                printf "%d|%.3f|%.3f|%.3f", samples, p50, p95, p99
            }'
    )"

    local failures
    failures="$(awk '/number of failed transactions:/ { print $5 }' "${summary_file}")"

    local average_latency
    average_latency="$(awk '/latency average =/ { print $4 }' "${summary_file}")"

    local tps
    tps="$(awk '/^tps =/ { print $3 }' "${summary_file}")"

    printf '%s|%s|%s|%s|%s\n' \
        "${benchmark_name}" \
        "${percentiles}" \
        "${failures}" \
        "${average_latency}" \
        "${tps}"
}

echo "query|samples|p50_ms|p95_ms|p99_ms|failures|average_ms|tps"
run_query_benchmark "wallet-ledger" "${script_dir}/wallet-ledger.sql"
run_query_benchmark "auth-refresh" "${script_dir}/auth-refresh-lookup.sql"
echo "raw_results=${benchmark_tmp_dir}"
