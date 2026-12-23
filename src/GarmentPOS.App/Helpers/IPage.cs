namespace GarmentPOS.App.Helpers;

/// <summary>Every page shown in the main window implements this, so the window can refresh it when opened.</summary>
public interface IPage
{
    void RefreshData();
}
