pipeline {
    agent any

    tools {
        dotnetsdk 'dotnet-sdk-8.0'
    }

    environment {
        DOTNET_CLI_TELEMETRY_OPTOUT = '1'
        DOTNET_NOLOGO = '1'
        NUGET_PACKAGES = "${WORKSPACE}/.nuget/packages"
    }

    stages {
        stage('Validate PostgreSQL') {
            steps {
                sh '''
                    test -n "$ICSCORE_TEST_POSTGRES" || {
                      echo "ICSCORE_TEST_POSTGRES must point to the disposable ICSCOREServiceAreaTests database."
                      exit 1
                    }
                '''
            }
        }

        stage('Restore locked') {
            steps {
                sh 'dotnet tool restore'
                sh 'dotnet restore UserApi.sln --locked-mode'
            }
        }

        stage('Release build') {
            steps {
                sh 'dotnet build UserApi.sln -c Release --no-restore'
            }
        }

        stage('PostgreSQL integration and full tests') {
            steps {
                sh '''
                    mkdir -p test-results/ci
                    dotnet test UserApi.Tests/UserApi.Tests.csproj \
                      -c Release \
                      --no-build \
                      --no-restore \
                      --logger "trx;LogFileName=release-tests.trx" \
                      --results-directory test-results/ci
                '''
            }
            post {
                always {
                    archiveArtifacts artifacts: 'test-results/ci/**', allowEmptyArchive: true
                }
            }
        }

        stage('Migration gates') {
            steps {
                sh '''
                    dotnet ef migrations has-pending-model-changes \
                      --project UserApi/UserApi.csproj \
                      --startup-project UserApi/UserApi.csproj \
                      --context ApiDbContext \
                      --no-build

                    dotnet ef migrations script \
                      --project UserApi/UserApi.csproj \
                      --startup-project UserApi/UserApi.csproj \
                      --context ApiDbContext \
                      --idempotent \
                      --no-build \
                      --output test-results/ci/migrations-idempotent.sql
                '''
            }
            post {
                always {
                    archiveArtifacts artifacts: 'test-results/ci/migrations-idempotent.sql', allowEmptyArchive: true
                }
            }
        }

        stage('Vulnerability audit') {
            steps {
                sh 'dotnet list UserApi.sln package --vulnerable --include-transitive'
            }
        }

        stage('Publish') {
            steps {
                sh 'dotnet publish UserApi/UserApi.csproj -c Release --no-build --no-restore -o publish'
            }
            post {
                success {
                    archiveArtifacts artifacts: 'publish/**', fingerprint: true
                }
            }
        }
    }
}
