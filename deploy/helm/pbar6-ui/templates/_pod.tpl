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
  seccompProfile:
    type: RuntimeDefault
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
      {{- range .Values.secrets }}
      - name: {{ . }}
        mountPath: /secrets/{{ . }}
        readOnly: true
      {{- end }}
volumes:
  - name: temporary
    emptyDir: {}
  {{- range .Values.secrets }}
  - name: {{ . }}
    secret:
      secretName: {{ . }}
  {{- end }}
{{- end }}
