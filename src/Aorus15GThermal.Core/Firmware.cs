namespace Aorus15GThermal.Core;

public interface IFirmware : IDisposable
{
    bool IsSimulation { get; }
    bool IsAvailable { get; }
    string StatusDetail { get; }

    /// <summary>Reads the firmware temperature/RPM getters. Must never throw.</summary>
    FirmwareReadings ReadSensors();

    /// <summary>Invokes a GB_WMIACPI_Set method. Must never throw.</summary>
    FirmwareResult Invoke(string method, IReadOnlyDictionary<string, object>? args);

    /// <summary>Drops cached WMI connections so they can be rebound after sleep/resume.</summary>
    void RefreshConnection();
}

public interface ISensorFeed : IDisposable
{
    SensorFrame Read(FirmwareReadings firmwareReadings);
    string SourceDescription { get; }
}
