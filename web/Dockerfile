# syntax=docker/dockerfile:1

FROM node:26-alpine AS build
WORKDIR /web
COPY package.json package-lock.json ./
RUN CYPRESS_INSTALL_BINARY=0 npm ci --ignore-scripts
COPY . ./
RUN npm run build

# Serves the app and proxies /api/ to the API on one origin (ADR 0003).
FROM nginxinc/nginx-unprivileged:1.30-alpine AS web
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /web/dist /usr/share/nginx/html
