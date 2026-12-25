FROM node:24-bookworm-slim AS frontend
WORKDIR /src

COPY My-Life-Admin-Frontend/package.json My-Life-Admin-Frontend/package-lock.json ./
RUN npm ci

COPY My-Life-Admin-Frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY My-Life-Admin-Backend/MyLife-Admin.csproj ./
RUN dotnet restore MyLife-Admin.csproj

COPY My-Life-Admin-Backend/ ./
RUN dotnet publish MyLife-Admin.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        curl poppler-utils libheif-examples libheif-plugin-libde265 \
        tesseract-ocr tesseract-ocr-eng tesseract-ocr-osd tesseract-ocr-swe \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
COPY --from=frontend /src/dist/mylife-admin/browser/ wwwroot/
RUN mkdir -p Data && chown $APP_UID Data

ENV ASPNETCORE_HTTP_PORTS=8080
ENV FileStorage__LocalRootPath=/app/Data/uploads
ENV LocalOcr__Enabled=true
EXPOSE 8080
USER $APP_UID

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s CMD curl -fsS http://localhost:8080/api/health -o /dev/null || exit 1

ENTRYPOINT ["dotnet", "MyLife-Admin.dll"]
