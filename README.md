# Speehive Campaign Hub

<p align="center">
  <img src="Assets/logo.png" alt="Speehive Logo" width="200"/>
</p>

<p align="center">
  <strong>Enterprise-Grade Automated AI Marketing Campaign Generation & Media Publishing Service</strong>
</p>

<p align="center">
  <a href="https://dotnet.microsoft.com/"><img src="https://img.shields.io/badge/.NET-10.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET 10"/></a>
  <a href="https://neon.tech/"><img src="https://img.shields.io/badge/PostgreSQL-Neon_DB-4169E1?style=for-the-badge&logo=postgresql&logoColor=white" alt="PostgreSQL"/></a>
  <a href="https://ai.google.dev/"><img src="https://img.shields.io/badge/Google_Gemini-3.5_Flash_Lite-4285F4?style=for-the-badge&logo=google&logoColor=white" alt="Gemini"/></a>
  <a href="https://www.aliyun.com/"><img src="https://img.shields.io/badge/DashScope-Qwen_Image_2.0-FF6A00?style=for-the-badge&logo=alibabacloud&logoColor=white" alt="DashScope"/></a>
  <a href="https://cloudinary.com/"><img src="https://img.shields.io/badge/Cloudinary-DotNet_SDK-3448C5?style=for-the-badge&logo=cloudinary&logoColor=white" alt="Cloudinary"/></a>
  <a href="https://www.docker.com/"><img src="https://img.shields.io/badge/Docker-Ready-2496ED?style=for-the-badge&logo=docker&logoColor=white" alt="Docker"/></a>
</p>

---

## 📖 Table of Contents

- [Overview](#-overview)
- [System Architecture](#-system-architecture)
- [Production Audit Architecture Roadmap](#-production-audit-architecture-roadmap)
  - [Phase 1: Options-Pattern Background Job Configuration](#phase-1-options-pattern-background-job-configuration)
  - [Phase 2: High-Performance Concurrency & Resource Isolation](#phase-2-high-performance-concurrency--resource-isolation)
  - [Phase 3: Production Readiness & Observability](#phase-3-production-readiness--observability)
  - [Phase 4: Security Hardening & Threat Mitigation](#phase-4-security-hardening--threat-mitigation)
- [End-to-End Workflows & Pipelines](#-end-to-end-workflows--pipelines)
  - [1. Event-to-Campaign Lifecycle](#1-event-to-campaign-lifecycle)
  - [2. Poster Generation & Watermarking Pipeline](#2-poster-generation--watermarking-pipeline)
  - [3. Interactive Feedback & Regeneration Flow](#3-interactive-feedback--regeneration-flow)
- [Database Schema & Indexing (ERD)](#-database-schema--indexing-erd)
- [Project Directory Structure](#-project-directory-structure)
- [Environment Configuration & Production Setup](#-environment-configuration--production-setup)
- [API Endpoints Catalog](#-api-endpoints-catalog)
- [Resilience, Rate Limiting & Security](#-resilience-rate-limiting--security)
- [Deployment Guide](#-deployment-guide)

---

## 🌟 Overview

**Speehive Campaign Hub** (`CampaignService`) is an automated marketing generation engine built for Speehive. It automatically transforms raw event listings into agency-quality social media copy, hashtags, CTAs, custom AI-generated poster graphics, and watermarked brand assets.

### Key Capabilities

- 🧠 **Context-Aware Copywriting**: Driven by Google Gemini 3.5 Flash Lite API, adhering strictly to Speehive's corporate brand voice.
- 🎨 **Generative AI Posters**: Visual poster creation using Alibaba Cloud DashScope (`qwen-image-2.0-pro`).
- 🏷️ **Dynamic Watermarking**: Automated logo overlay and CDN upload via Cloudinary SDK.
- ⏱️ **Autonomous Queue Processing**: A background hosted worker (`CampaignGenerationJob`) that monitors deadlines and processes pending events.
- 🛡️ **Production Audit Hardened**: Configurable worker parameters, bounded parallel processing, database indexing, rate limiting, and startup guards.

---

## 🏛️ System Architecture

The microservice adopts a clean, layered architecture separating HTTP controllers, background workers, external AI services, and relational persistence.

```mermaid
flowchart TB
    subgraph ClientLayer ["API Clients & Consumer Applications"]
        UI["Web Dashboard / Angular Frontend"]
        ExternalCallers["HTTP REST Clients / Automation Tools"]
    end

    subgraph ServiceLayer ["Core Web API Service (.NET 10)"]
        API["CampaignController<br/>(REST Endpoints & Rate Limiters)"]
        Worker["CampaignGenerationJob<br/>(Hosted Background Worker)"]
        Middleware["GlobalExceptionHandler<br/>(ProblemDetails RFC 7807)"]
    end

    subgraph IntegrationLayer ["External AI & Media Services"]
        Gemini["Google Gemini 3.5 Flash Lite API<br/>(Copywriting & Prompt Engine)"]
        DashScope["Alibaba DashScope API<br/>(Qwen Image 2.0 Pro)"]
        Cloudinary["Cloudinary CDN<br/>(Overlay & Watermark Engine)"]
    end

    subgraph DatabaseLayer ["Persistence Layer"]
        NeonDB[("PostgreSQL Database<br/>(Events & Campaigns)")]
    end

    UI --> API
    ExternalCallers --> API
    API --> NeonDB
    API --> Gemini
    API --> DashScope

    Worker -->|1. Poll Due Events| NeonDB
    Worker -->|2. Generate Copy| Gemini
    Worker -->|3. Generate Poster| DashScope
    DashScope -->|4. Raw Image URL| Cloudinary
    Cloudinary -->|5. Watermarked Asset URL| Worker
    Worker -->|6. Save Campaign| NeonDB

    classDef client fill:#e1f5fe,stroke:#0288d1,stroke-width:2px,color:#01579b;
    classDef core fill:#ede7f6,stroke:#7e57c2,stroke-width:2px,color:#4527a0;
    classDef data fill:#e8f5e9,stroke:#4caf50,stroke-width:2px,color:#1b5e20;
    classDef ai fill:#fff3e0,stroke:#ff9800,stroke-width:2px,color:#e65100;
    classDef storage fill:#fce4ec,stroke:#ec407a,stroke-width:2px,color:#880e4f;

    class UI,ExternalCallers client;
    class API,Worker,Middleware core;
    class NeonDB data;
    class Gemini,DashScope ai;
    class Cloudinary storage;
```

---

## 🛠️ Production Audit Architecture Roadmap

The Speehive Campaign Hub architecture incorporates production-grade standards across four core audit phases:

### Phase 1: Options-Pattern Background Job Configuration

Instead of hardcoded execution intervals or static concurrency limits, the service uses the ASP.NET Core **Options Pattern** with startup validation:

- **Strongly Typed Settings (`BackgroundJobSettings`)**:
  - `Enabled` (bool): Global toggle to enable/disable background job processing.
  - `IntervalMinutes` (int): Execution delay between queue polling cycles.
  - `MaxConcurrentJobs` (int): Maximum concurrent AI generation tasks allowed per worker.
- **Fail-Fast Validation (`ValidateOnStart()`)**:
  - Validates configuration at application startup using DataAnnotations (`[Range(1, 1440)]`, `[Range(1, 20)]`).
  - Prevents application launch if background settings are missing or out of valid ranges.

---

### Phase 2: High-Performance Concurrency & Resource Isolation

To eliminate thread contention and scale event processing safely:

- **Bounded Parallel Execution (`Parallel.ForEachAsync`)**:
  - Replaces single-thread sequential loops with concurrent async task processing bounded by `MaxConcurrentJobs`.
- **Per-Task DI Scope Isolation**:
  - Creates a dedicated `IServiceScope` and fresh `AppDbContext` instance for every parallel event task, preventing EF Core thread-safety crashes.
- **Transaction Boundaries & Optimistic Locking**:
  - Wraps event status updates (`Pending` ➔ `Started` ➔ `Draft` ➔ `Generated`) in database transactions to prevent race conditions across multi-node workers.
- **Differentiated Error Classification**:
  - **Non-retryable Errors**: Content inspection failures (Green Net) or account credit exhaustion immediately flag the campaign as `Generated` (with fallback image) to avoid infinite retry loops.
  - **Retryable Errors**: Transient network glitches or API rate-limit throttles preserve `Draft` status for retry on the next cycle.

---

### Phase 3: Production Readiness & Observability

- **Database Index Optimization**:
  - Added indexes on `Events(ApprovalDeadline, Status)` and `Campaigns(EventId, Status)` to optimize polling query performance.
- **HTTP Resilience Policies (`Microsoft.Extensions.Http.Resilience`)**:
  - Typed `HttpClient` registrations for Gemini and DashScope configured with retry, circuit breaker, and timeout policies (`60s` for text, `120s` for images).
- **Health Checks (`/healthz` / `/db-test`)**:
  - Active monitoring endpoints verifying database connectivity and external service health.
- **Distributed Locking Strategy**:
  - Prepared for multi-container cloud deployments (Postgres lock or Quartz.NET) to prevent duplicate execution across scaled instances.

---

### Phase 4: Security Hardening & Threat Mitigation

- **Tiered Rate Limiting**:
  - `Global`: 200 req/min
  - `ReadOnly`: 100 req/min
  - `AiGeneration`: 10 req/min
  - `ImageGeneration`: 5 req/min
  - `BatchGeneration`: 1 req/5min
- **Prompt Injection Defense**:
  - Regular expression sanitization (`SanitizeAiOutput`) strips HTML/script tags from AI outputs prior to persistence.
- **Kestrel & Transport Security**:
  - 10 MB maximum request payload cap, HSTS enabled for production, and strict CORS policies.
- **Global Error Standards**:
  - Centralized `GlobalExceptionHandler` returning RFC 7807 `ProblemDetails` to avoid internal stack trace leakage.

---

## 🔄 End-to-End Workflows & Pipelines

### 1. Event-to-Campaign Lifecycle

The complete lifecycle from an event approval deadline to a published campaign is illustrated below:

```mermaid
sequenceDiagram
    autonumber
    actor Admin as Marketing Team / User
    participant Worker as CampaignGenerationJob
    participant DB as PostgreSQL (Neon DB)
    participant Gemini as Google Gemini 3.5 Flash Lite
    participant DashScope as DashScope (Qwen 2.0)
    participant Cloudinary as Cloudinary CDN

    Worker->>DB: Poll Pending events (ApprovalDeadline <= UtcNow)
    DB-->>Worker: Return queue of events (max 20)
    Worker->>DB: Update Event status = "Started"
    Worker->>Gemini: Request campaign copy (Title, Desc, EventType, Dates)
    Gemini-->>Worker: Return campaign JSON (Post, Hashtags, CTA, ImagePrompt)
    Worker->>DB: Insert Campaign record (Status = "Draft")

    Worker->>DashScope: Submit ImagePrompt (1080x1350 resolution)
    DashScope-->>Worker: Return generated AI poster URL
    Worker->>Cloudinary: Upload & apply Speehive logo overlay
    Cloudinary-->>Worker: Return watermarked CDN image URL
    Worker->>DB: Update Campaign (ImageUrl & Status = "Generated")

    Admin->>DB: Fetch generated campaign draft
    DB-->>Admin: Return Campaign details & Watermarked Image URL
```

---

### 2. Poster Generation & Watermarking Pipeline

When visual assets are created, the system routes prompts through image generation and branding overlay steps:

```mermaid
flowchart TB
    S1["Step 1: Event Context Input<br/>Title, Location, Date & Event Type"]
    S2["Step 2: AI Prompt Construction<br/>Google Gemini 3.5 Flash Lite Engine"]
    S3["Step 3: AI Poster Generation<br/>Alibaba DashScope Qwen 2.0 (1080x1350)"]
    S4["Step 4: Logo Watermarking & Storage<br/>Cloudinary CDN Layer Overlay Engine"]

    S1 -->|1. Pass Event Data| S2
    S2 -->|2. Dispatch Image Prompt| S3
    S3 -->|3. Send Raw Poster URL| S4

    classDef step1 fill:#e1f5fe,stroke:#0288d1,stroke-width:2px,color:#01579b;
    classDef step2 fill:#fff3e0,stroke:#ff9800,stroke-width:2px,color:#e65100;
    classDef step3 fill:#f3e5f5,stroke:#ab47bc,stroke-width:2px,color:#4a148c;
    classDef step4 fill:#e8f5e9,stroke:#66bb6a,stroke-width:2px,color:#1b5e20;

    class S1 step1;
    class S2 step2;
    class S3 step3;
    class S4 step4;
```

#### Step-by-Step Breakdown:

> [!NOTE]
> 1. **Prompt Construction**: `GeminiService` creates a structured visual prompt detailing lighting, style, color palette, and subjects appropriate for the event type.
> 2. **AI Poster Rendering**: `ImageGenerationService` dispatches the prompt to Alibaba Cloud DashScope (`qwen-image-2.0-pro`).
> 3. **Logo Layering**: `CloudinaryService` fetches the raw output and overlays the Speehive logo (`Gravity: North`, `Y: 100`, `Fit`).
> 4. **Asset Publishing**: The final HTTPS secure Cloudinary URL is persisted in PostgreSQL.

---

### 3. Interactive Feedback & Regeneration Flow

Users can refine generated copy using natural language feedback:

```mermaid
sequenceDiagram
    autonumber
    actor User as Marketing Manager
    participant Controller as CampaignController
    participant DB as AppDbContext
    participant Gemini as GeminiService

    User->>Controller: POST /api/Campaign/regenerate/{id} (Feedback)
    Controller->>DB: Retrieve existing Campaign & Event details
    DB-->>Controller: Return Event & Campaign entities
    Controller->>Gemini: RegenerateCampaignAsync(EventDetails, PreviousPost, Feedback)
    Gemini-->>Controller: Return updated campaign copy & new image prompt
    Controller->>DB: Save updated Campaign Post, Hashtags, CTA & ImagePrompt
    DB-->>Controller: Save changes confirmed
    Controller-->>User: Return updated CampaignDto
```

---

## 🗄️ Database Schema & Indexing (ERD)

The database consists of two core entities managed via Entity Framework Core:

```mermaid
erDiagram
    EVENT ||--o{ CAMPAIGN : "has many"

    EVENT {
        Guid Id PK "Unique Event Identifier"
        string Title "Event Name"
        string Description "Detailed Event Summary"
        string Location "Event Venue / Platform"
        string EventType "Conference, Workshop, Festival, etc."
        DateTime StartTime "Start Date & Time"
        DateTime EndTime "End Date & Time"
        string GoogleEventId "External Calendar Sync ID"
        string Status "Pending | Started | Generated"
        DateTime ApprovalDeadline "Target Generation Cutoff [INDEXED]"
        string DesignerImageUrl "Optional Custom Artwork URL"
        string DesignerUploadedBy "Uploader ID / Name"
        DateTime DesignerUploadedAt "Upload Timestamp"
    }

    CAMPAIGN {
        int CampaignId PK "Auto Increment Primary Key"
        Guid EventId FK "Foreign Key to EVENT [INDEXED]"
        string CampaignPost "Generated Social Copy"
        string Hashtags "Branded & Industry Hashtags"
        string CTA "Call to Action Text"
        string ImagePrompt "AI Poster Generation Prompt"
        string ImageUrl "Watermarked CDN Banner URL"
        string Status "Draft | Generated | Published [INDEXED]"
        DateTime CreatedAt "Record Creation Timestamp"
    }
```

---

## 📁 Project Directory Structure

```text
SpeehiveCampaignHub/
├── CampaignService/
│   ├── Assets/                       # Logos and fallback assets
│   ├── BackgroundJobs/
│   │   └── CampaignGenerationJob.cs   # Polling worker for campaign generation
│   ├── Controllers/
│   │   └── CampaignController.cs     # REST API Endpoints & Rate Limiting
│   ├── Data/
│   │   └── AppDbContext.cs           # Entity Framework Core DbContext & Indexing
│   ├── DTOs/
│   │   ├── CampaignDto.cs            # Campaign response DTO
│   │   └── EventDto.cs               # Event response DTO
│   ├── Middleware/
│   │   └── GlobalExceptionHandler.cs # Global RFC 7807 error handler
│   ├── Migrations/                   # EF Core database migrations
│   ├── Models/
│   │   ├── Campaign.cs               # Campaign domain model
│   │   ├── Event.cs                  # Event domain model
│   │   ├── GeminiCampaignResponse.cs # Structured AI response parser
│   │   ├── RegenerateCampaignRequest.cs
│   │   └── UpdateCampaignRequest.cs
│   ├── Services/
│   │   ├── CloudinaryService.cs      # Image upload & logo overlay service
│   │   ├── GeminiService.cs          # Gemini AI text generation engine
│   │   └── ImageGenerationService.cs # DashScope poster generation engine
│   ├── .env.example                  # Environment configuration template
│   ├── appsettings.json              # Service configuration file
│   ├── CampaignService.csproj        # .NET 10 project file
│   ├── Dockerfile                    # Multi-stage production container setup
│   └── docker-compose.yml            # Container orchestration file
├── SpeehiveCampaignHub.slnx          # Solution file
└── README.md                         # Project documentation
```

---

## 🔑 Environment Configuration & Production Setup

In production environments, credentials and background parameters should be configured using **Environment Variables** (or via a `.env` file when running Docker containers).

### Required Production Environment Variables

| Variable Name | App Setting Equivalent | Required | Description |
| :--- | :--- | :---: | :--- |
| `ConnectionStrings__DefaultConnection` | `ConnectionStrings:DefaultConnection` | Yes | PostgreSQL Connection String (Neon DB or self-hosted PostgreSQL). |
| `Gemini__ApiKey` | `Gemini:ApiKey` | Yes | API Key for Google Gemini API. |
| `Gemini__DailyTokenBudget` | `Gemini:DailyTokenBudget` | No | Daily token cap for Gemini calls (Default: `100000`). |
| `DashScope__ApiKey` | `DashScope:ApiKey` | Yes | API Key for Alibaba Cloud DashScope (`qwen-image-2.0-pro`). |
| `Cloudinary__CloudName` | `Cloudinary:CloudName` | Yes | Cloudinary Cloud Name. |
| `Cloudinary__ApiKey` | `Cloudinary:ApiKey` | Yes | Cloudinary API Key. |
| `Cloudinary__ApiSecret` | `Cloudinary:ApiSecret` | Yes | Cloudinary API Secret. |
| `Cloudinary__LogoPublicId` | `Cloudinary:LogoPublicId` | No | Public ID of logo overlay asset in Cloudinary (Default: `New_logo_lpkjn7`). |
| `BackgroundJob__Enabled` | `BackgroundJob:Enabled` | No | Toggle to enable/disable background job (Default: `true`). |
| `BackgroundJob__IntervalMinutes` | `BackgroundJob:IntervalMinutes` | No | Polling execution interval in minutes (Default: `1`). |
| `BackgroundJob__MaxConcurrentJobs` | `BackgroundJob:MaxConcurrentJobs` | No | Maximum parallel AI generation tasks (Default: `3`). |

### `.env` Production Template Example

Create a `.env` file in the `CampaignService/` folder:

```env
# Database Connection String (PostgreSQL / Neon DB)
ConnectionStrings__DefaultConnection=Host=neon-db-instance.neon.tech;Database=speehive_db;Username=db_user;Password=db_password;SSL Mode=Require;

# Google Gemini AI Key
Gemini__ApiKey=your_production_gemini_api_key

# Alibaba Cloud DashScope Key
DashScope__ApiKey=your_production_dashscope_api_key

# Cloudinary Account Credentials
Cloudinary__CloudName=your_cloudinary_cloud_name
Cloudinary__ApiKey=your_cloudinary_api_key
Cloudinary__ApiSecret=your_cloudinary_api_secret

# Background Worker Settings (Production Audit)
BackgroundJob__Enabled=true
BackgroundJob__IntervalMinutes=1
BackgroundJob__MaxConcurrentJobs=3
```

> [!IMPORTANT]
> The service executes **Startup Validation** on launch. Missing or placeholder values (`YOUR_...`) will trigger an exception and halt execution to prevent unauthenticated API requests.

---

## 📡 API Endpoints Catalog

All REST routes are hosted under `/api/Campaign`. Rate-limiting tiers are applied dynamically to every request.

| Method | Endpoint Route | Rate Limit Policy | Request Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/Campaign/events` | `ReadOnly` *(100/min)* | Fetch paginated list of scheduled events (`skip`, `take`). |
| `POST` | `/api/Campaign/generate/{eventId}` | `AiGeneration` *(10/min)* | Instantly generate an AI campaign for a specific event ID. |
| `POST` | `/api/Campaign/generate-all` | `BatchGeneration` *(1/5min)*| Batch generate copy for up to 20 pending events. |
| `GET` | `/api/Campaign/campaigns` | `ReadOnly` *(100/min)* | Fetch paginated list of all campaigns. |
| `GET` | `/api/Campaign/drafts` | `ReadOnly` *(100/min)* | Fetch campaigns in `Draft` status awaiting image generation. |
| `PUT` | `/api/Campaign/update/{campaignId}` | `AiGeneration` *(10/min)* | Manually edit post copy, hashtags, CTA, or image prompt. |
| `POST` | `/api/Campaign/regenerate/{campaignId}`| `AiGeneration` *(10/min)* | Regenerate campaign copy using natural language user feedback. |
| `POST` | `/api/Campaign/generate-image/{campaignId}`| `ImageGeneration` *(5/min)*| Trigger poster generation & logo watermarking for a campaign. |
| `GET` | `/db-test` | *None* | Health check route verifying PostgreSQL connection state. |

---

## 🛡️ Resilience, Rate Limiting & Security

```mermaid
flowchart TD
    Req["Incoming HTTP Request"] --> RateLimit{"ASP.NET Core Rate Limiter"}
    RateLimit -->|Exceeded Limit| R429["429 Too Many Requests"]
    RateLimit -->|Within Limit| Kestrel{"Kestrel Payload Size Check"}
    Kestrel -->|> 10MB| R413["413 Payload Too Large"]
    Kestrel -->|<= 10MB| Controller["CampaignController"]
    Controller -->|Error Occurred| ExceptionHandler["GlobalExceptionHandler"]
    ExceptionHandler --> RFC7807["RFC 7807 ProblemDetails Response"]
```

- **Kestrel Request Limits**: Configured to `10 MB` maximum request body size.
- **Tiered Rate Limiters**:
  - `Global`: 200 requests / minute
  - `ReadOnly`: 100 requests / minute
  - `AiGeneration`: 10 requests / minute
  - `ImageGeneration`: 5 requests / minute
  - `BatchGeneration`: 1 request / 5 minutes
- **Global Error Handling**: Standardized error payload formatting via `GlobalExceptionHandler` returning RFC 7807 `ProblemDetails`.

---

## 🚀 Deployment Guide

### Option 1: Docker Compose (Recommended)

1. Clone repository and set up environment file:
   ```bash
   cp CampaignService/.env.example CampaignService/.env
   # Edit .env with your production credentials
   ```

2. Run using Docker Compose:
   ```bash
   docker-compose up -d --build
   ```

3. Monitor service logs:
   ```bash
   docker-compose logs -f campaignservice
   ```

### Option 2: Local .NET CLI Run

1. Navigate to the project directory:
   ```bash
   cd CampaignService
   ```

2. Apply database migrations:
   ```bash
   dotnet ef database update
   ```

3. Start the application:
   ```bash
   dotnet run
   ```

---

## 📄 License

This repository is proprietary software owned by **Speehive**. All rights reserved.
