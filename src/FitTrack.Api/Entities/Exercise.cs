namespace FitTrack.Api.Entities;

public class Exercise
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int MuscleGroupId { get; set; }
    public MuscleGroup MuscleGroup { get; set; } = null!;
    public int EquipmentTypeId { get; set; }
    public EquipmentType EquipmentType { get; set; } = null!;
    public string? Description { get; set; }
    public string? ImagePath { get; set; }
    public bool IsCustom { get; set; }
    public int? CreatedById { get; set; }
    public User? CreatedBy { get; set; }
    public bool IsDeleted { get; set; }
}
