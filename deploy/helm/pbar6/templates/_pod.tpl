{{- define "pbar6.labels" -}}
app.kubernetes.io/name: pbar6
app.kubernetes.io/instance: {{ .Release.Name }}
app.kubernetes.io/component: {{ .Values.mode }}
{{- end }}

{{- define "pbar6.pod" -}}
terminationGracePeriodSeconds: 60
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
  - name: worker
    image: {{ required "Set the image of the script with --set image=..." .Values.image | quote }}
    args: {{ .arguments | toJson }}
    env:
      - name: PBAR6_CONFIG
        value: /settings/settings.json
      {{- range $name, $value := .Values.environment }}
      - name: {{ $name }}
        value: {{ $value | quote }}
      {{- end }}
      {{- if .Values.trustedCertificates }}
      - name: SSL_CERT_FILE
        value: /certificates/ca-bundle.crt
      {{- end }}
    resources: {{ .Values.resources | toJson }}
    securityContext:
      allowPrivilegeEscalation: false
      readOnlyRootFilesystem: true
      capabilities:
        drop: ["ALL"]
    volumeMounts:
      - name: settings
        mountPath: /settings
        readOnly: true
      - name: temporary
        mountPath: /tmp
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
  - name: settings
    configMap:
      name: {{ .Release.Name }}-settings
  - name: temporary
    emptyDir: {}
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

{{- define "pbar6.companyLabels" -}}
{{- with .Values.labels }}
{{ toYaml . }}
{{- end }}
{{- end }}

{{- define "pbar6.companyAnnotations" -}}
{{- with .Values.annotations }}
annotations: {{- toYaml . | nindent 2 }}
{{- end }}
{{- end }}
