ARG BASE
FROM ${BASE}
ARG PROGRAM=Pbar6.Web
ENV PROGRAM=${PROGRAM}
WORKDIR /app
COPY . .
USER 1001
ENTRYPOINT ["/bin/sh", "-c", "exec dotnet /app/${PROGRAM}.dll \"$@\"", "pbar"]
