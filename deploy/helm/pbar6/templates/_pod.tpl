{{- define "pbar6.labels" -}}
app.kubernetes.io/name: pbar6
app.kubernetes.io/instance: {{ .Release.Name }}
app.kubernetes.io/component: {{ .Values.mode }}
{{- end }}

{{- define "pbar6.pod" -}}
terminationGracePeriodSeconds: 60
securityContext:
  runAsNonRoot: true
  seccompProfile:
    type: RuntimeDefault
containers:
  - name: worker
    image: {{ required "Set the image of the script with --set image=..." .Values.image | quote }}
    args: {{ .arguments | toJson }}
    env:
      - name: PBAR6_CONFIG
        value: /settings/settings.json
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
  {{- range .Values.secrets }}
  - name: {{ . }}
    secret:
      secretName: {{ . }}
  {{- end }}
{{- end }}
