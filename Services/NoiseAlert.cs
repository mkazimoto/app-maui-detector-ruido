using SQLite;

namespace DetectorBarulho.Services;

public sealed class NoiseAlert
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    public DateTime OccurredAt { get; set; }

    public double NoiseIntensityDbfs { get; set; }

    public string NoiseType { get; set; } = string.Empty;
}
