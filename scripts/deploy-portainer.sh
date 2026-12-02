#!/bin/sh
# Redeploys a Portainer compose stack with a pinned ClubGear image, then waits until the stack's
# container runs that exact image (and, if DEPLOY_HEALTH_URL is set, answers below HTTP 500).
#
# Required: PORTAINER_URL, PORTAINER_API_KEY, PORTAINER_STACK_ID, CLUBGEAR_IMAGE
# Optional: DEPLOY_HEALTH_URL, DEPLOY_TIMEOUT_SECONDS (default 300), DEPLOY_POLL_SECONDS (default 5)
#
# The stack file must reference the image as ${CLUBGEAR_IMAGE}; this script sets that stack
# environment variable and asks Portainer to pull. Needs curl and jq.
set -eu

: "${PORTAINER_URL:?PORTAINER_URL is not set}"
: "${PORTAINER_API_KEY:?PORTAINER_API_KEY is not set}"
: "${PORTAINER_STACK_ID:?PORTAINER_STACK_ID is not set}"
: "${CLUBGEAR_IMAGE:?CLUBGEAR_IMAGE is not set}"
timeout="${DEPLOY_TIMEOUT_SECONDS:-300}"

api() {
  method="$1"; path="$2"; shift 2
  curl --fail-with-body --silent --show-error -X "$method" \
    -H "X-API-Key: $PORTAINER_API_KEY" "$@" "${PORTAINER_URL%/}/api$path"
}

stack="$(api GET "/stacks/$PORTAINER_STACK_ID")"
endpoint="$(printf '%s' "$stack" | jq -r '.EndpointId')"
project="$(printf '%s' "$stack" | jq -r '.Name')"
file="$(api GET "/stacks/$PORTAINER_STACK_ID/file" | jq -r '.StackFileContent')"

case "$file" in
  *'${CLUBGEAR_IMAGE}'*|*'${CLUBGEAR_IMAGE:'*) ;;
  *)
    echo "Stack '$project' does not reference \${CLUBGEAR_IMAGE}; pinning the image would do nothing." >&2
    exit 1
    ;;
esac

payload="$(printf '%s' "$stack" | jq --arg file "$file" --arg image "$CLUBGEAR_IMAGE" '{
  stackFileContent: $file,
  env: (((.Env // []) | map(select(.name != "CLUBGEAR_IMAGE"))) + [{name: "CLUBGEAR_IMAGE", value: $image}]),
  prune: false,
  pullImage: true
}')"

echo "Deploying $CLUBGEAR_IMAGE to Portainer stack '$project' (id $PORTAINER_STACK_ID, endpoint $endpoint)..."
if ! response="$(api PUT "/stacks/$PORTAINER_STACK_ID?endpointId=$endpoint" \
  -H 'Content-Type: application/json' --data "$payload")"; then
  echo "Portainer refused the redeploy: $response" >&2
  exit 1
fi

filters="$(jq -rn --arg p "$project" '{label: ["com.docker.compose.project=\($p)"]} | @uri')"
elapsed=0
state=unknown
while [ "$elapsed" -lt "$timeout" ]; do
  state="$(api GET "/endpoints/$endpoint/docker/containers/json?all=true&filters=$filters" \
    | jq -r --arg image "$CLUBGEAR_IMAGE" \
      '[.[] | select(.Image == $image) | .State] | if length == 0 then "missing" else unique | join(",") end')"

  if [ "$state" = "running" ]; then
    if [ -z "${DEPLOY_HEALTH_URL:-}" ]; then
      echo "Stack '$project' runs $CLUBGEAR_IMAGE."
      exit 0
    fi
    code="$(curl --silent --output /dev/null --write-out '%{http_code}' --max-time 10 "$DEPLOY_HEALTH_URL" || true)"
    if [ "$code" -ge 200 ] 2>/dev/null && [ "$code" -lt 500 ]; then
      echo "Stack '$project' runs $CLUBGEAR_IMAGE; $DEPLOY_HEALTH_URL answered $code."
      exit 0
    fi
    state="running, $DEPLOY_HEALTH_URL answered ${code:-nothing}"
  fi

  sleep "${DEPLOY_POLL_SECONDS:-5}"
  elapsed=$((elapsed + ${DEPLOY_POLL_SECONDS:-5}))
done

echo "Stack '$project' did not come up with $CLUBGEAR_IMAGE within ${timeout}s (last state: $state)." >&2
echo "Check the container logs in Portainer; a failed database migration shows up there." >&2
exit 1
