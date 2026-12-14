# CampusCare

Smart Hostel & Maintenance Management System for Air University Islamabad. The shared Razor interface uses the navy and royal blue CampusCare design. See [ARCHITECTURE.md](ARCHITECTURE.md) for the three tiers, database relationships, permissions and current scope.

## Quick start on Windows

Install the .NET 10 SDK (10.0.401 or later .NET 10 feature band) and open PowerShell in the extracted CampusCare folder.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project Api -- --urls http://localhost:5080
```

Open http://localhost:5080. This demo creates a fresh persistent `campuscare-residence.db` SQLite database with sample rooms, hostels, users and complaints. The previous demo database remains in its original file. Use separate browser profiles if you want to show all roles together.

| Role | Email | Demo password |
|---|---|---|
| Student | student@campuscare.test | CampusCare!2026 |
| Technician | staff@campuscare.test | CampusCare!2026 |
| Administrator | admin@campuscare.test | CampusCare!2026 |
| North Residence warden | warden@campuscare.test | CampusCare!2026 |
| Finance Officer | finance@campuscare.test | CampusCare!2026 |
| Super Admin | superadmin@campuscare.test | CampusCare!2026 |

1. As student, open **Report an issue**, enter the room and issue, and submit.
2. As administrator, open the complaint in the queue, choose a technician and assign it. Keep this dashboard open to see updates.
3. As technician, open **My jobs**, start repair, write a repair note and send it for verification.
4. As administrator, verify and close, or return the job for rework.
5. As student, check notifications and open the resolved complaint to submit a rating.

## Demonstrate residence operations

1. Sign in as the student and open **Residence portal → Rooms**. Request a bed in North Residence.
2. Sign in as the North Residence warden in another browser profile. Open **Residence portal → Allocations** and approve or reject the request. Rejections require a reason.
3. Check the student’s allocation and notifications. Approved requests immediately count toward room occupancy. Release an allocated bed from the warden view.
4. Publish a North Residence announcement as the warden. A student with an active allocation there can see it in the Announcements tab.
5. Sign in as the administrator. Under **Residence portal → Management**, create a warden, a hostel and a room.

The administrator handles maintenance assignments and verification in the maintenance workspace. The separate warden account handles residence allocations and announcements for its assigned hostel.

## Local PostgreSQL with Docker Desktop

```powershell
Copy-Item .env.example .env
notepad .env
docker compose up --build
```

Set a private alphanumeric PostgreSQL password and a private JWT secret of 32 or more bytes in `.env`. Open http://localhost:5080. Compose is a loopback-only development setup with demo accounts. It uses the included EF Core PostgreSQL migration and persists records in a named volume. Browse the database with a PostgreSQL client at localhost port 5432, database and username `campuscare`. Save your own database password for use with the client.

## Supabase PostgreSQL and published PWA

Use the connection parameters from your Supabase dashboard. For IPv4-only hosts choose the **session pooler**. Set the following on the API host:

- `ConnectionStrings__Campus` with the Npgsql connection string, for example `Host=YOUR_HOST;Port=5432;Database=postgres;Username=YOUR_USER;Password=YOUR_PASSWORD;SSL Mode=Require`.
- `Jwt__Key` with a separate high-entropy secret.
- `BootstrapAdmin__Email` and `BootstrapAdmin__Password` to provision the first administrator. Password must be at least 12 characters. Remove the bootstrap settings once that account has been created.
- Optional `Ai__ApiKey` and `Ai__Model` for the Semantic Kernel OpenAI connector. The default model is `gpt-4o-mini`. With no key, the assistant returns matched source excerpts and skips automated classification.
- Run in Production and serve behind HTTPS with WebSocket support. Configure your proxy to omit query strings from access logs because SignalR uses a query token for WebSocket handshakes. Deployment can serve the API and installable Blazor WASM PWA together from the Docker image. Use the browser's install action on the published HTTPS origin.

The administrator creates technician accounts in Management. Students self-register. Database and AI credentials belong on the server only.

## Android and Windows MAUI Blazor Hybrid

Use Visual Studio with the .NET Multi-platform App UI development workload for Windows, including Windows SDK and WebView2. With the API already running, choose the **Mobile** project and **Windows Machine** target. If needed run `dotnet workload restore Mobile/Mobile.csproj` from a Developer PowerShell.

The default URL is `http://localhost:5080/`. For a hosted API, set `CAMPUSCARE_API` to its HTTPS origin before launching Visual Studio or the app. Sign in as student once while online to populate the per-account SQLite cache. Close the app, stop the API or disconnect the network, and reopen the app to see cached complaints. Local session credentials use MAUI SecureStorage. Sign-out clears the cache.

In Visual Studio, choose an Android emulator as the **Mobile** project target to try the Android presentation. The debug build connects to `http://10.0.2.2:5080/`, the Android emulator address for your Windows host. For a physical device or a release APK, set the deployed HTTPS origin in `Mobile/MauiProgram.cs` before building.

## Tests and viva evidence

```powershell
dotnet test Tests/Tests.csproj
```

The automated test uses a disposable SQLite database and calls the API as student, administrator, technician and an unrelated student. It checks authentication, role enforcement, ownership, assignment, stale edit rejection, repair, verification and a one-time rating.

For the real-user demonstration, ask five people to complete the workflow. Record role, task, completion, issue observed and resulting fix. For submission evidence, keep your deployed link, device walkthrough, test output and actual user feedback.

## Solution structure

- Domain — shared models, entities and status rules.
- Api — authenticated HTTP and SignalR transport and dependency injection.
- BLL — validation, workflow services, repository contracts, cache, background classification and Semantic Kernel retrieval.
- DAL — EF Core context, repository, database initialization and PostgreSQL migrations.
- Shared — Razor interface and typed REST client.
- Web — browser application and PWA assets.
- Mobile — Android and Windows MAUI Blazor Hybrid host and offline SQLite cache.
- Tests — xUnit domain and API workflow tests.

## Dashboard release scope

The administrator overview uses the reference design's navy sidebar, campus banner, summary cards,
activity feed and light/dark control. Occupancy, maintenance charts and announcements use the
existing authorized API. The on-screen counts reflect the current database. Search opens the
maintenance queue and filters requests by description, room or request code.

## Finance and fees

1. Sign in as Finance Officer and open Finance. Create a fee structure, for example Monthly hostel fee, PKR 1,000.
2. Issue one invoice, or select Issue in bulk and choose up to 100 students. Set the billing month and due date and enter any discount, scholarship amount or fine. A student can have one invoice per fee structure and billing month.
3. Sign in as a billed student and open My fees. Select Record payment reference. Enter a cash or bank-transfer reference and amount, then submit it for verification. This records a claim against an invoice and does not move money through a payment gateway.
4. As Finance Officer or Super Admin, check the actual payment and select Approve or Reject. A rejection needs a reason. A pending or rejected payment does not reduce the balance. A verified partial payment does.
5. Open Prepare receipt and Download PDF on an approved payment. Finance managers and administrators can open Prepare Excel report and Download Excel for an invoice report. Use the browser for downloads.
6. Read the applicable payment decision in the student's Notifications. Admin can review finances and export reports. Super Admin can also create administrator and finance accounts from Management.

Payment references are unique. Payment verification, the updated invoice balance and the student notification are saved in one database operation. A concurrent invoice change is rejected and can be retried after refreshing.

```mermaid
flowchart LR
    A["Finance issues invoice"] --> B["Student submits reference"]
    B --> C{"Finance verifies payment"}
    C -->|Approved| D["Balance reduced and receipt available"]
    C -->|Rejected| E["Reason sent and balance retained"]
```

## Upgrade an existing installation

- Back up your database before starting the upgraded API. Use the same connection configuration to retain existing application data. PostgreSQL applies outstanding migrations on startup, including FinanceOperations, HostelDailyOperations, and HostelFacilities. The SQLite demo adds the finance and residence tables and room metadata while keeping existing rows.
- If you use .NET User Secrets, copy the original Api project's `UserSecretsId` into the corresponding property group in the new Api.csproj, or initialize and populate the secrets for the new project. The release contains no machine-specific secret ID or credentials.
- To generate an auditable PostgreSQL script, install the matching `dotnet-ef` tool and run `dotnet ef migrations script --idempotent --project DAL --startup-project Api`. Review the script before applying it to a hosted database.
- For production, configure `BootstrapSuperAdmin__Email` and `BootstrapSuperAdmin__Password` alongside your existing database and JWT configuration. Remove the bootstrap settings after provisioning. Use the Super Admin account to create the Finance Officer account.
- The PostgreSQL migration enables row-level security on the new fee tables. CampusCare uses the backend database owner connection and its own authorized API for finance operations. The finance data does not require Supabase Data API policies.
- For Android local testing, use Debug and the project-relative manifest property. Replace the emulator host in the Android branch of `Mobile/MauiProgram.cs` with your PC Wi-Fi address before installing on a physical device. The backend must also listen on that address.

```powershell
dotnet build .\Mobile\Mobile.csproj --force -f net10.0-android -r android-arm64 -c Debug "-p:AndroidManifest=Platforms\Android\AndroidManifest.Debug.xml" -p:AndroidPackageFormats=apk -p:EmbedAssembliesIntoApk=true
```

## Hostel operations walkthrough

1. **Admin → Residence portal → Management** creates a hostel, assigns its warden and adds rooms. Set the hostel type and policy and each room's building, floor, room type and capacity. Use **Hostels → Edit hostel** and **Rooms → Open room** to edit existing details. Hostel type is a displayed classification.
2. **Admin → Residents** creates student accounts and edits resident profiles. **Student → My profile** saves department, semester, phone, guardian and emergency contact. A warden's resident directory lists active residents in their assigned hostel only.
3. **Student → Residence portal → Rooms** requests an available bed. **Warden → Residence portal → Allocations** approves or rejects it. Approving reserves capacity. Check in on arrival. Use Transfer room to move an active allocation to an available room within the warden's scope. Check out on departure to release capacity.
4. **Warden → Residence portal → Rooms → Open room** records inspection notes and displays room history. Recorded room transfers appear in the source and destination room histories.
5. **Student → Visitors & leave** submits a dated visitor request or leave application once they have an active allocation. A warden or administrator reviews the request. For an approved visitor, record entry on the visit date and exit afterward. Rejections require a reason. Request dates are evaluated in Pakistan Standard Time.
6. **Warden → Residence portal → Announcements** publishes a hostel notice. Use Finance and Maintenance for invoicing and work orders.

```mermaid
flowchart TD
  A["Student requests a bed"] --> B{"Warden reviews"}
  B -->|Approve| C["Bed reserved"]
  B -->|Reject| D["Reason sent"]
  C --> E["Check in"]
  E --> F["Optional room transfer"]
  E --> G["Check out"]
  F --> G
  G --> H["Bed available"]
```

For the updated native Android screens, build and install a new APK; the browser uses the updated interface as soon as the new API is running.

## Release coverage

The finance addition includes fee structures, individual and bulk invoices, discounts, manual fines,
cash and bank references, partial payments, review history, notifications, approved-payment PDF
receipts and Excel invoice reporting. Hostel operations include a resident directory and profiles, facility metadata, bed check-in and check-out, transfers, inspections, visitor logs and leave requests.

Open scope includes recurring generation and installment schedules, automated penalties and gateway
payments, advanced financial breakdowns and PDF reports, staff attendance and HR,
student document uploads and admission records, independently managed buildings and floors, repair attachments, advanced maintenance,
a general audit log, role customization, system settings, and the remaining advanced dashboard and AI
features in the enterprise specification.

## Password recovery

The shared web and Android sign-in screen offers **Forgot password?** for every account role. On the API host configure `Smtp__Host`, `Smtp__Port` (default 587), `Smtp__From`, and, for authenticated relays, `Smtp__Username` and `Smtp__Password`. The SMTP relay must support STARTTLS and allow your sender address. Configure these server-side. Use an account with a real inbox to test delivery.

Enter the registered email, copy the emailed reset code into the form, and choose a new password of 10–128 characters. The code expires after 20 minutes and becomes invalid once the password is changed. Keep ASP.NET Core Data Protection keys on persistent storage if codes must survive redeployment. Existing sessions expire on their original schedule. Rebuild the APK to include the updated sign-in screen.

## DevOps Pipeline
This project is built and deployed with Jenkins and Docker. (Section by Ali)
This project uses Git, Jenkins, Docker, Prometheus and Grafana. (Section by partner)
Automated pipeline test: Jenkins triggers on every push.

Monitoring check: dashboard keeps working after redeploy.

## DevOps Pipeline
This project is built and deployed with Jenkins and Docker. (Section by Ali)

## DevOps Pipeline
This project uses Git, Jenkins, Docker, Prometheus and Grafana. (Section by partner)

Automated pipeline test: Jenkins triggers on every push.

Automated pipeline test: Jenkins triggers on every push.
