# Build context = repo root.
FROM node:24-alpine AS build
WORKDIR /web
COPY Frontend/package.json Frontend/package-lock.json ./
RUN npm ci
COPY Frontend/ ./
RUN npm run build

FROM nginx:alpine
COPY Frontend/nginx.conf /etc/nginx/conf.d/default.conf
# Angular application builder emits the browser bundle under dist/web/browser.
COPY --from=build /web/dist/web/browser /usr/share/nginx/html
EXPOSE 80
