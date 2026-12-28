# Sitecore XP 10.5 Integration Design & Discovered Schemas

All Sitecore connectors operate in **strictly READ-ONLY mode** (`SELECT` / `GET` only). No `INSERT`, `UPDATE`, `DELETE`, `TRUNCATE`, `ALTER`, or `DROP` statements are ever executed against Sitecore databases.

---

## 1. Inspected Sitecore XP 10.5 Environment (`sitecore105demosc.dev.local`)

- **SQL Server**: `SOURCEVED02`
- **Reporting Database**: `sitecore105demo_Reporting`
- **Master Database**: `sitecore105demo_Master`
- **Web Database**: `sitecore105demo_Web`
- **xConnect IIS Site**: `https://sitecore105demoxconnect.dev.local`
- **Identity Server IIS Site**: `https://sitecore105demoidentityserver.dev.local`

---

## 2. Discovered Reporting Database Schema (`sitecore105demo_Reporting`)

| Analytics Domain | Verified Tables & Key Columns |
|---|---|
| **System KPIs & Daily Trends** | `dbo.Fact_SystemMetrics` (`Date`, `TotalVisits`, `TotalEngagementValue`, `TotalTimeOnSite`, `TotalPageviews`) |
| **Page Performance** | `dbo.Fact_PageByUrlMetrics` / `dbo.Fact_PageMetrics` (`Date`, `DimensionKeyId`, `Visits`, `Value`, `Bounces`, `Conversions`, `Pageviews`, `TimeOnPage`, `Converted`) + `dbo.DimensionKeys` (`DimensionKeyId`, `DimensionKey`) |
| **Campaigns** | `dbo.Fact_CampaignMetrics` (`Date`, `DimensionKeyId`, `Visits`, `Value`, `Bounces`, `Conversions`, `Pageviews`, `TimeOnSite`, `Converted`) + `dbo.DimensionKeys` |
| **Goals** | `dbo.Fact_GoalMetrics` (`Date`, `DimensionKeyId`, `Visits`, `Value`, `Count`, `Conversions`, `Converted`) + `dbo.DimensionKeys` |
| **Traffic Sources / Channels** | `dbo.Fact_ChannelMetrics` (`Date`, `DimensionKeyId`, `Visits`, `Value`, `Bounces`, `Conversions`, `TimeOnSite`, `Pageviews`, `Converted`) + `dbo.DimensionKeys` |
| **Devices** | `dbo.Fact_DeviceTypeMetrics` (`Date`, `DimensionKeyId`, `Visits`, `Value`, `Conversions`) + `dbo.DimensionKeys` |
| **Geography** | `dbo.Fact_CountryMetrics` (`Date`, `DimensionKeyId`, `Visits`, `Value`, `Conversions`) + `dbo.DimensionKeys` |
| **Segments** | `dbo.Segments` (`SegmentId`, `Status`) + `dbo.SegmentRecords` (`SegmentRecordId`, `SegmentId`, `Date`) + `dbo.Fact_SegmentMetrics` (`SegmentRecordId`, `Visits`, `Value`, `Conversions`, `TimeOnSite`, `Pageviews`, `Converted`) |

---

## 3. Discovered Content Database Schemas (`sitecore105demo_Master` & `sitecore105demo_Web`)

- `dbo.Items` (`ID`, `Name`, `TemplateID`, `MasterID`, `ParentID`, `Created`, `Updated`)
- `dbo.SharedFields`, `dbo.UnversionedFields`, `dbo.VersionedFields` (`ItemId`, `FieldId`, `Value`, `Updated`)

Used read-only to compare `Master` vs. `Web` items by `ID` and `Updated` timestamp to detect unpublished items and pending changes.

---

## 4. Read-Only Security & Limitations

- Use a dedicated SQL login with `db_datareader` only on `sitecore105demo_Reporting`, `sitecore105demo_Master`, and `sitecore105demo_Web`.
- Unique Visitors is not directly stored as a pre-aggregated scalar in `Fact_SystemMetrics`; when unavailable from SQL alone, `UniqueVisitors` is explicitly marked `IsAvailable = false` rather than fabricating zero.
- xConnect OData/Client API integration requires the VM's xConnect client certificate thumbprint (`Sitecore:XConnectCertificateThumbprint`).
