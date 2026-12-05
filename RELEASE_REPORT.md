# CampusCare hostel operations release

## Delivered

- Student profiles with academic, guardian and emergency-contact details. Admin can create student accounts and edit profiles. The warden directory is scoped to assigned hostels.
- Hostel editing, residence-type and policy fields, building/floor/room-type metadata, capacity updates, transfers, check-in, check-out and inspection history.
- Dated visitor and leave requests, warden/admin review, rejection reasons, visitor entry and exit, and notifications.
- Six existing roles, including finance and Super Admin. Previous maintenance, announcements, finance, invoices, payment verification, receipts and report workflows remain in this release.

## Database

HostelDailyOperations and HostelFacilities are additive PostgreSQL migrations. The full idempotent migration script is in database/postgres-idempotent.sql. Existing SQLite demos receive the new schema on startup. The new PostgreSQL profile, request and room-log tables have row-level security enabled. See README for backing up and reusing the existing Supabase connection.

## Verification

- The .NET 10 SDK built the API, Web, Domain, BLL, DAL and Shared projects. A temporary in-process build-task workaround was used for this executor's named-pipe restriction and is outside the ZIP.
- 12 tests passed, including scoped profile editing, facilities, visitor entry and exit, leave rejection, room transfer, inspections and check-out.
- A local API process served the Blazor entry point. A simulated earlier SQLite schema was upgraded with its existing student account preserved.
- The PostgreSQL migration script was generated and model/snapshot agreement was verified. Live Supabase and Android device testing remain pending.

## Remaining specification

The current release covers core residence operations. Staff attendance and HR, student admission documents, separately managed facilities hierarchy, repair attachments, automatic billing, payment gateway integration, and extended reports remain open. Hostel type is metadata rather than an eligibility rule.

## Executive dashboard update

Admin and Super Admin can open the redesigned executive dashboard for 14 operational and finance indicators, hostel occupancy, maintenance status, a six-month verified payment chart, announcements and recent maintenance activity. Dashboard shortcuts open the existing modules. The building indicator counts building names recorded on rooms. Fee collection uses approval dates in UTC. Bed occupancy reflects active allocations, and the checked-in resident count uses check-in status.

This update changes the shared UI and uses the existing APIs and database schema. The API and Blazor WebAssembly built on SDK 10.0.401 using a temporary in-process WebAssembly task workaround outside the source archive. All 12 existing tests passed. A fresh SQLite demo served the Blazor entry point and the dashboard's residence, complaint and finance endpoints for both administrator roles. Browser rendering, live Supabase and Android remain unverified. Android compilation requires the MAUI Android workload.

The master specification still calls for independent building, floor and bed records, extended reporting and auditing, and maintenance attachments. See the earlier remaining specification for other open workflows.
