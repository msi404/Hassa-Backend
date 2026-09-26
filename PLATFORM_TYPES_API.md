# Platform types API: display order

Each platform type now exposes `orderIndex`, a non-negative integer. It orders the
platform types themselves; it does not reorder the platforms nested inside a type.

## Read

```http
GET /api/v1/PlatformTypes?SortBy=OrderIndex&SortDir=asc
```

Lower values appear first. This is also the default when `SortBy` is omitted.
Use `SortDir=desc` to reverse the index order. Equal indexes are sorted by `Id`
ascending so pagination is stable. Existing filters, pagination and explicit sorts
such as `SortBy=NameEn&SortDir=asc` remain available.

`orderIndex` appears in list/detail responses and simplified platform-type DTOs.
Existing rows and creates that omit the field receive `0`. Duplicate indexes are
allowed. Consider assigning `10`, `20`, `30`, etc. to leave room for insertions.

## Save

Use the existing authorized dashboard endpoints:

```http
POST /api/v1/PlatformTypes
PUT /api/v1/PlatformTypes/{id}
Content-Type: application/json
```

```json
{
  "name": "Games",
  "nameEn": "Games",
  "imagePath": "/images/platform-types/games.png",
  "orderIndex": 20
}
```

The existing name requirements still apply to PUT; it is not a partial-update
endpoint. An omitted or null `orderIndex` on PUT preserves its current value.
Explicit `0` resets it to the first priority. Negative values fail validation.
For a rearranged list, save each changed type's index and then refetch the list.
These individual updates are not an atomic batch reorder.

## Database rollout

Apply the `AddPlatformTypeOrderIndex` migration before running this backend:

```powershell
dotnet ef database update --project Hassa_Backend/Hassa_Backend.csproj
```

The migration adds the column with default `0` and an index on `(OrderIndex, Id)`.
The default list ordering changes from most recently changed to display order.
Clients that need recency ordering should request their desired sort explicitly.
