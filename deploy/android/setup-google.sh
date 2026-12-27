#!/usr/bin/env bash
# Run once in Google Cloud Shell as a Firebase project administrator.
# Creates only new, dedicated resources. Never reuse an existing provider or account.
set -euo pipefail
project=${1:?provide Firebase project ID}
app=${2:?provide the Android Firebase app ID}
[[ $project =~ ^[a-z][a-z0-9-]{4,28}[a-z0-9]$ && $app =~ ^1:([0-9]+):android:[a-f0-9]+$ ]]
number=${BASH_REMATCH[1]}
[[ "$(gcloud projects describe "$project" --format='value(projectNumber)')" == "$number" ]] ||
  { echo 'Project number does not match app ID'; exit 1; }
pool=mydefense-apk
account="mydefense-apk@$project.iam.gserviceaccount.com"
provider="projects/$number/locations/global/workloadIdentityPools/$pool/providers/github"
echo "Target $project ($number), $app"
echo "Create a new pool, GitHub provider and service account with staging release access."
read -r -p "Type the project ID again to confirm: " confirm </dev/tty
[[ "$confirm" == "$project" ]]
gcloud services enable iam.googleapis.com iamcredentials.googleapis.com sts.googleapis.com \
  firebaseappdistribution.googleapis.com --project="$project"
gcloud iam workload-identity-pools create "$pool" --project="$project" --location=global \
  --display-name="MyDefense Android staging"
condition="assertion.repository_id=='1135820285' && assertion.repository_owner_id=='54564460'"
condition+=" && assertion.repository=='kinggusi/myDefense' && assertion.ref=='refs/heads/dev'"
condition+=" && assertion.workflow_ref=='kinggusi/myDefense/.github/workflows/android-staging.yml@refs/heads/dev'"
condition+=" && assertion.environment=='android-staging' && assertion.repository_visibility=='public'"
condition+=" && assertion.event_name in ['push','workflow_dispatch']"
gcloud iam workload-identity-pools providers create-oidc github --project="$project" \
  --location=global --workload-identity-pool="$pool" \
  --issuer-uri="https://token.actions.githubusercontent.com" \
  --attribute-mapping='google.subject=assertion.repository_id' --attribute-condition="$condition"
gcloud iam service-accounts create mydefense-apk --project="$project" \
  --display-name="MyDefense Android staging"
gcloud iam roles create mydefenseStagingRelease --project="$project" \
  --title="MyDefense staging release" --stage=GA \
  --permissions=firebaseappdistro.releases.list,firebaseappdistro.releases.update
gcloud iam service-accounts add-iam-policy-binding "$account" --project="$project" \
  --role=roles/iam.workloadIdentityUser \
  --member="principal://iam.googleapis.com/projects/$number/locations/global/workloadIdentityPools/$pool/subject/1135820285" \
  --quiet >/dev/null
gcloud projects add-iam-policy-binding "$project" --role="projects/$project/roles/mydefenseStagingRelease" \
  --member="serviceAccount:$account" --condition=None --quiet >/dev/null
echo "FIREBASE_APP_ID=$app"
echo "WIF_PROVIDER=$provider"
echo "WIF_ACCOUNT=$account"
