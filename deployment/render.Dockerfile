FROM node:22-bookworm-slim AS frontend
WORKDIR /web
COPY Focus.Web/package.json Focus.Web/package-lock.json ./
RUN npm ci
COPY Focus.Web/ ./
RUN VITE_API_BASE_URL=/ npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0.401 AS backend
WORKDIR /source
COPY global.json Directory.Build.props ./
COPY Focus.Api/ Focus.Api/
COPY Focus.Application/ Focus.Application/
COPY Focus.Domain/ Focus.Domain/
COPY Focus.Avatar/Assets/Runtime/Appearance/ThemeColors.cs Focus.Avatar/Assets/Runtime/Appearance/
COPY Focus.Engine/ Focus.Engine/
COPY Focus.Infrastructure/ Focus.Infrastructure/
RUN dotnet restore Focus.Api/Focus.Api.csproj --locked-mode \
    && dotnet publish Focus.Api/Focus.Api.csproj -c Release --no-restore -o /publish /p:UseAppHost=false

FROM caddy:2 AS proxy
FROM mcr.microsoft.com/dotnet/aspnet:10.0.12
WORKDIR /app
USER root
RUN install -d -m 0700 -o "$APP_UID" -g "$APP_UID" /var/focus/keys
COPY --from=proxy /usr/bin/caddy /usr/local/bin/caddy
COPY --from=backend /publish/ ./
COPY --from=frontend /web/dist/ /srv/focus/web/
COPY deployment/Caddyfile.render deployment/start-render.sh /etc/focus/
ENV PORT=10000 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://127.0.0.1:8080 \
    Authentication__KeyDirectory=/var/focus/keys \
    Http__TrustedProxies__0=127.0.0.1
EXPOSE 10000
USER $APP_UID
HEALTHCHECK --interval=30s --timeout=10s --start-period=15s \
  CMD ["dotnet", "Focus.Api.dll", "--probe-ready"]
ENTRYPOINT ["bash", "/etc/focus/start-render.sh"]
