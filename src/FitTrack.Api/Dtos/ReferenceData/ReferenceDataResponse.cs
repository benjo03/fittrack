namespace FitTrack.Api.Dtos.ReferenceData;

// UsageCount is the number of records that use the item. The item cannot be deleted while it is above zero.
public sealed record ReferenceDataResponse(int Id, string Name, int UsageCount);
