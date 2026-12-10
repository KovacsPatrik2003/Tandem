# syntax=docker/dockerfile:1

# Base images are pinned to exact patch versions so a rebuild is reproducible; bump them deliberately.

# ---- deps ----
FROM --platform=$BUILDPLATFORM node:24.24.0-alpine3.25 AS deps
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci

# ---- dev (used by docker-compose.override.yml: source is bind-mounted, Vite hot reloads) ----
FROM node:24.24.0-alpine3.25 AS dev
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
EXPOSE 5173
CMD ["npm", "run", "dev", "--", "--host", "0.0.0.0", "--port", "5173"]

# ---- build (static output is architecture independent, so it runs on the build host) ----
FROM deps AS build
ARG APP_VERSION=0.0.0-dev
COPY . .
RUN VITE_APP_VERSION=$APP_VERSION npm run build-only

# ---- runtime ----
FROM nginxinc/nginx-unprivileged:1.29.8-alpine3.23 AS runtime
ARG APP_VERSION=0.0.0-dev
LABEL org.opencontainers.image.title="tandem-web" \
      org.opencontainers.image.description="Tandem issue tracker web UI (nginx + Vue SPA)" \
      org.opencontainers.image.source="https://github.com/KovacsPatrik2003/Tandem" \
      org.opencontainers.image.version=$APP_VERSION
# Swarm default: every API replica's own IP, the service VIP as fallback (see nginx/default.conf.template).
# Plain compose: API_UPSTREAM=api:8080.
ENV API_UPSTREAM=tasks.api:8080 \
    API_FALLBACK=api:8080
COPY nginx/security-headers.conf nginx/api-proxy.conf /etc/nginx/snippets/
COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --start-period=10s --retries=3 \
    CMD wget -q --spider http://127.0.0.1:8080/healthz || exit 1
