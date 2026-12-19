namespace FitTrack.Api.Entities;

// A lookup table that holds only a unique name. Lets one generic service manage all of them.
public interface IReferenceData
{
    int Id { get; set; }

    string Name { get; set; }
}
