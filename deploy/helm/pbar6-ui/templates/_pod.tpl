{{- define "pbar6-ui.labels" -}}
app.kubernetes.io/name: pbar6-ui
app.kubernetes.io/instance: {{ .Release.Name }}
app.kubernetes.io/component: {{ .component }}
{{- end }}

{{- define "pbar6-ui.pod" -}}
terminationGracePeriodSeconds: 60
automountServiceAccountToken: false
securityContext:
  runAsNonRoot: true
  {{- if .Values.seccomp }}
  seccompProfile:
    type: RuntimeDefault
  {{- end }}
{{- with .Values.pod }}
{{ toYaml . }}
{{- end }}
containers:
  - name: {{ .component }}
    image: {{ required "Set the image with --set image=..." .Values.image | quote }}
    env:
      - name: PBAR6_UI_PORT
        value: "8080"
      - name: PBAR6_UI_PLACES
        value: {{ required "Set the places with --set places={load}" (join "," .Values.places) | quote }}
      - name: PBAR6_UI_PRODUCTION_CHANGES
        value: {{ .Values.productionChanges | quote }}
      - name: PBAR6_UI_MOST_JOBS
        value: {{ .Values.mostCommandsAtOnce | quote }}
      - name: PBAR6_UI_SHOWS_PAGES
        value: {{ eq .component "ui" | quote }}
      - name: PBAR6_UI_HELPS_RUNS
        value: {{ eq .component "worker" | quote }}
      - name: DOTNET_EnableDiagnostics
        value: "0"
      {{- if and .Values.gitlab.project (eq .component "ui") }}
      - name: PBAR6_UI_GITLAB
        value: {{ .Values.gitlab.address | quote }}
      - name: PBAR6_UI_GITLAB_PROJECT
        value: {{ .Values.gitlab.project | quote }}
      - name: PBAR6_UI_GITLAB_TOKEN_FILE
        value: /gitlab/token
      {{- end }}
      {{- range $name, $value := .Values.environment }}
      - name: {{ $name }}
        value: {{ $value | quote }}
      {{- end }}
      {{- if .Values.trustedCertificates }}
      - name: SSL_CERT_FILE
        value: /certificates/ca-bundle.crt
      {{- end }}
    ports:
      - name: http
        containerPort: 8080
    readinessProbe:
      httpGet:
        path: /healthy
        port: http
      periodSeconds: 10
    livenessProbe:
      httpGet:
        path: /healthy
        port: http
      initialDelaySeconds: 20
      periodSeconds: 20
      failureThreshold: 5
      timeoutSeconds: 5
    resources: {{ .resources | toJson }}
    securityContext:
      allowPrivilegeEscalation: false
      readOnlyRootFilesystem: true
      capabilities:
        drop: ["ALL"]
    volumeMounts:
      - name: temporary
        mountPath: /tmp
      {{- if and .Values.gitlab.project (eq .component "ui") }}
      - name: gitlab
        mountPath: /gitlab
        readOnly: true
      {{- end }}
      {{- if .Values.trustedCertificates }}
      - name: certificates
        mountPath: /certificates
        readOnly: true
      {{- end }}
      {{- range .Values.secrets }}
      - name: {{ . }}
        mountPath: /secrets/{{ . }}
        readOnly: true
      {{- end }}
volumes:
  - name: temporary
    emptyDir: {}
  {{- if and .Values.gitlab.project (eq .component "ui") }}
  - name: gitlab
    secret:
      secretName: {{ required "Set gitlab.secret to the secret with the token" .Values.gitlab.secret }}
  {{- end }}
  {{- if .Values.trustedCertificates }}
  - name: certificates
    configMap:
      name: {{ .Release.Name }}-certificates
      items:
        - key: ca-bundle.crt
          path: ca-bundle.crt
  {{- end }}
  {{- range .Values.secrets }}
  - name: {{ . }}
    secret:
      secretName: {{ . }}
  {{- end }}
{{- end }}

{{- define "pbar6-ui.companyLabels" -}}
{{- with .Values.labels }}
{{ toYaml . }}
{{- end }}
{{- end }}

{{- define "pbar6-ui.companyAnnotations" -}}
{{- with .Values.annotations }}
annotations: {{- toYaml . | nindent 2 }}
{{- end }}
{{- end }}
