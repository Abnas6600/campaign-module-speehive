# ==========================================
# Stage 1: Build & Publish
# ==========================================
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy only the project file first to restore dependencies (better Docker caching)
COPY CampaignService.csproj ./

# Restore NuGet packages
RUN dotnet restore

# Copy the rest of the application files
COPY . .

# Build and publish the application in Release mode
RUN dotnet publish -c Release -o /app/publish --no-restore

# ==========================================
# Stage 2: Runtime Environment
# ==========================================
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Copy only the published output from the build stage
COPY --from=build /app/publish .

# Configure Kestrel to listen on port 8085
ENV ASPNETCORE_URLS=http://+:8085

# Expose port 8085
EXPOSE 8085

# Run the application as a non-root user for security best practices
USER app

# Define the command to start the application
ENTRYPOINT ["dotnet", "CampaignService.dll"]