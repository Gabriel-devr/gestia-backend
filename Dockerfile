FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /codigo

COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/ src/
RUN dotnet publish src/Plataforma.Api --configuration Release --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

USER $APP_UID
EXPOSE 8080

# A hospedagem escolhe a porta em PORT. O exec deixa o dotnet receber o aviso de parada, para devolver
# à fila o documento que estiver sendo lido.
CMD ["sh", "-c", "exec dotnet Plataforma.Api.dll --urls http://+:${PORT:-8080}"]
