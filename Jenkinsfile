pipeline {
  agent any
  options { timestamps(); disableConcurrentBuilds() }
  triggers { githubPush() }          // GitHub webhook se auto-trigger

  environment {
    IMAGE = 'bakhatali/campuscare'   // <-- apna Docker Hub username
    TAG   = "${env.BUILD_NUMBER}"
    COMPOSE_PROJECT_NAME = 'campuscare'
  }

  stages {
    stage('1. Pull Code') {
      steps { checkout scm }
    }

    stage('2. Build + Unit Tests') {
      steps { sh 'docker build --target test -t campuscare-test:${TAG} .' }
    }

    stage('3. Build Docker Image') {
      steps { sh 'docker build -t ${IMAGE}:${TAG} -t ${IMAGE}:latest .' }
    }

    stage('4. Security Scan (Trivy)') {
      steps {
        sh '''
          docker run --rm \
            -v /var/run/docker.sock:/var/run/docker.sock \
            -v trivy-cache:/root/.cache \
            aquasec/trivy:latest image \
            --exit-code 1 --severity CRITICAL --ignore-unfixed --no-progress \
            ${IMAGE}:${TAG}
        '''
      }
    }

    stage('5. Push Image') {
      when { expression { env.GIT_BRANCH?.endsWith('main') } }
      steps {
        withCredentials([usernamePassword(credentialsId: 'dockerhub',
                         usernameVariable: 'DH_USER', passwordVariable: 'DH_PASS')]) {
          sh '''
            echo "$DH_PASS" | docker login -u "$DH_USER" --password-stdin
            docker push ${IMAGE}:${TAG}
            docker push ${IMAGE}:latest
          '''
        }
      }
    }

    stage('6. Deploy (old container stop -> new container)') {
      when { expression { env.GIT_BRANCH?.endsWith('main') } }
      steps {
        withCredentials([string(credentialsId: 'postgres-password', variable: 'POSTGRES_PASSWORD'),
                         string(credentialsId: 'jwt-key',           variable: 'JWT_KEY')]) {
          sh '''
            export APP_IMAGE=${IMAGE}:${TAG}
            docker compose -f compose.yaml up -d --no-build --remove-orphans
          '''
        }
      }
    }

    stage('7. Smoke Test') {
      steps {
        sh '''
          for i in $(seq 1 12); do
            if docker run --rm --network campuscare-net curlimages/curl:latest -fsS http://app:8080/healthz; then
              echo "App is healthy"
              exit 0
            fi
            echo "Attempt $i failed, retrying in 10s..."
            sleep 10
          done
          echo "Smoke test failed"
          exit 1
        '''
      }
    }
  }   // <-- yeh "stages" ka closing bracket tha jo missing tha

  post {
    success { echo "Deployed ${IMAGE}:${TAG}" }
    failure { echo 'Pipeline failed - console output check karo' }
    always  { sh 'docker image prune -f || true' }
  }
}
