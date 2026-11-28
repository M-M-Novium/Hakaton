# WebApp šaltera: statički bild koji servira nginx i prosleđuje /api, /health i /hubs API-ju.
# Build kontekst je koren repoa (zajednički .dockerignore): docker build -f webapp/Dockerfile .

FROM node:22-alpine AS build
WORKDIR /app
COPY webapp/package.json webapp/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY webapp/ ./
RUN npm run build

FROM nginx:1.30-alpine
# Adresa API-ja unutar Compose mreže; menja se promenljivom okruženja bez novog bilda.
ENV API_UPSTREAM=http://api:8080 \
    NGINX_ENTRYPOINT_LOCAL_RESOLVERS=1
COPY webapp/nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
HEALTHCHECK --interval=10s --timeout=3s --start-period=5s --retries=6 \
  CMD wget --quiet --spider http://127.0.0.1/ || exit 1
