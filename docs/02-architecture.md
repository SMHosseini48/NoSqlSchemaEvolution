# معماری فنی پروژه

## معماری کلی

پروژه با ASP.NET Core و MongoDB پیاده‌سازی شده و endpointها با Minimal API تعریف می‌شوند. راه‌اندازی سرویس‌ها، تنظیمات MongoDB و ثبت وابستگی‌ها در `Program.cs` انجام می‌شود.

## لایه‌های معماری

### 1. لایه‌ی Presentation

Endpointهای اصلی:

- POST /api/datasets/{datasetId}/ingest
- GET /api/datasets/{datasetId}/schema
- GET /api/datasets/{datasetId}/schema/history

در محیط Development از Swagger پشتیبانی می‌شود.

### 2. لایه‌ی Application Services

منطق اصلی در `SchemaEvolutionService` است:

- بررسی وجود اسکیما برای dataset
- ایجاد اسکیما جدید یا تکامل اسکیما موجود
- اعمال منطق evolution بر اساس mode و theta
- ذخیره اسکیما و batch پس از پذیرش

کلاس‌های کمکی:

- `TypeInferenceHelper`: استنباط نوع از JSON
- `TypeConflictResolver`: حل تضاد نوع بین batch و اسکیما

### 3. لایه‌ی Data Access

- `SchemaRepository`: ذخیره و بازیابی اسکیما و history
- `DatasetRepository`: درج رکوردها در collection مربوط به dataset
- `MongoJsonSchemaSync`: ساخت و اعمال validator روی collection

### 4. لایه‌ی Models و Enums

- `SchemaDefinition`
- `IngestionRequest`
- `IngestionResult`
- `BatchAnalysis`

Enumها:

- `IngestionMode`: ManualSchema / SampleInference
- `SchemaSource`: Manual / Inferred
- `DataType`: Integer / Float / String / Boolean / Date
- `FieldProperty`: Required / Optional

## ثبت وابستگی‌ها در DI

در `Program.cs` این موارد ثبت می‌شوند:

- `IMongoClient` و `IMongoDatabase`
- `SchemaRepository`
- `DatasetRepository`
- `MongoJsonSchemaSync`
- `ISchemaEvolutionService`

## جریان اجرایی یک درخواست

### حالت 1: ایجاد اسکیما برای نخستین بار

- ManualSchema: اسکیمای دستی ارسال‌شده توسط کاربر
- SampleInference: استنباط اسکیما از داده‌ها

### حالت 2: وجود اسکیما قبلی

1. batch جدید تحلیل می‌شود
2. با اسکیما فعلی مقایسه می‌شود
3. در صورت تطابق کامل، فقط آمارها به‌روزرسانی می‌شوند
4. در صورت تفاوت، بر اساس منبع اسکیما مسیر evolution یا rejection اجرا می‌شود

## مدیریت MongoDB

Collectionها:

- `schemas`: آخرین نسخه‌ی اسکیما برای هر dataset
- `schema_history`: نسخه‌های قبلی اسکیما
- `dataset_{datasetId}`: رکوردهای داده

پس از ایجاد یا به‌روزرسانی اسکیما، یک JSON Schema validator روی collection اعمال می‌شود.

## قواعد evolution

- در ManualSchema افزودن فیلد جدید یا تغییر نوع مجاز نیست.
- در Inferred تکامل اسکیما مجاز است، به شرطی که تضاد نوع قابل حل باشد.
- تضاد نوع‌ها با منطق conflict resolution حل می‌شوند.
