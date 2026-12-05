# CampusCare architecture

The maintenance workflow runs from a shared Razor screen to PostgreSQL through three tiers. For example, when a student submits a plumbing complaint, the API reads the student ID from the JWT. The business service validates the request, creates the complaint and first history entry, and asks the repository to save them. Once the save succeeds, the service queues classification and signals connected dashboards to refresh via the API.

```mermaid
flowchart TD
    P["Tier 1 · Blazor PWA and MAUI Hybrid"] -->|"HTTPS and JSON"| A["ASP.NET Core REST API"]
    A --> B["Tier 2 · CampusService and workflow rules"]
    B --> R["Repository contract"]
    R --> D["Tier 3 · EF Core repository and migrations"]
    D --> DB[("PostgreSQL")]
    B --> H["SignalR adapter"]
    H --> P
```

| Project | Responsibility |
| --- | --- |
| Web, Mobile, Shared | Shared Razor screens, responsive CSS and REST calls through `ApiClient`. MAUI stores a per-student SQLite cache of downloaded complaints for offline reading. |
| API | Hosts the web app, validates JWTs, maps authenticated actors to service calls, translates service outcomes into HTTP responses and implements the SignalR event adapter. |
| BLL | Owns input validation, assignment and status rules, notifications, cache coordination, document retrieval and background classification. The service depends on the repository, token and event contracts. |
| DAL | Implements repository queries and change tracking, maps data with EF Core, applies PostgreSQL migrations and translates write conflicts into business outcomes. |
| Domain | Holds records used in requests and responses, domain entities and the complaint state machine used by the service. |

The DAL implements the repository interface declared by the BLL. The API wires them together through dependency injection. The UI projects share API contracts through the Domain project. The BLL has no reference to EF Core. If two wardens edit the same ticket, EF Core checks its original version during the update. The first write succeeds and the second receives an HTTP 409, prompting the second user to refresh.

## Database relationships

```mermaid
erDiagram
    Users ||--o{ Complaints : submits
    Users o|--o{ Complaints : assigned_to
    Categories ||--o{ Complaints : classifies
    Complaints ||--o{ StatusEvent : records
    Users ||--o{ Notices : receives
    Users {
        uuid Id PK
        text Email UK
        text Name
        text Hash
        text Role
    }
    Complaints {
        uuid Id PK
        uuid StudentId FK
        uuid StaffId FK
        text Category FK
        text Room
        text Description
        text Status
        text Priority
        timestamptz Created
        int Version
    }
    StatusEvent {
        int Id PK
        uuid ComplaintId FK
        text Status
        text Notes
        timestamptz At
    }
    Categories {
        text Name PK
    }
    Notices {
        bigint Id PK
        uuid UserId FK
        text Text
        boolean Read
    }
    Documents {
        int Id PK
        text Text
    }
```

A student owns each complaint. An assigned technician is optional until assignment. Each complaint belongs to one category and can have multiple history entries. A notice belongs to one user. Documents contain shared guidance used by the retrieval assistant. The DAL migration is the source of truth for every column and constraint.

## Access and result handling

| Role in the maintenance MVP | Record access | Actions |
| --- | --- | --- |
| Student | Own complaints and notifications | Register, report issues, track progress, rate resolved work |
| Admin, shown as Warden in the UI | All maintenance complaints | Assign staff, verify repairs, reopen work, manage staff and categories |
| Maintenance staff | Complaints currently assigned to that account and own notifications | Start work, record repair notes, submit for verification |

The API enforces route roles. DAL ownership filters restrict which records each actor can read or update. Service outcomes map to 400 for invalid input, 401 for invalid sign-in, 404 for missing or inaccessible records and 409 for stale writes.

Categories and guidance documents are cached in memory for ten minutes and cleared after corresponding edits. The assistant retrieves excerpts before calling Semantic Kernel and returns excerpts when model configuration is absent. The in-memory classification queue retries failures up to three times. It can lose pending classification work on restart. Complaints themselves are committed before classification starts.

## Residence operations

The residence endpoints delegate to `ResidenceService`. `ResidenceRepository` implements its query contract and uses the same scoped context as the maintenance repository. The PostgreSQL migration adds four tables.

```mermaid
erDiagram
    Users o|--o{ Hostel : oversees
    Hostel ||--o{ ResidenceRoom : contains
    ResidenceRoom ||--o{ Allocation : holds
    Users ||--o{ Allocation : requests
    Hostel o|--o{ Bulletin : receives
```

Allocation approval increments the room concurrency token and writes the allocation, occupancy-relevant status and notification in one EF Core save. A filtered unique index permits one pending or active allocation per student. Wardens can act within assigned hostels. Hostel-targeted announcements are visible to its active residents.

## Scope and verification

Implemented workflows include complaint tracking, inventory creation, room requests and allocation decisions, and targeted bulletin publishing. Full inventory editing and deletion, student profile administration, hostel-scoped maintenance, file evidence and full hostel reports remain pending. Live Supabase, MAUI device builds and feedback from five real users require target-environment verification.
