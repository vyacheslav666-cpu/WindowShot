namespace WindowShot;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var instanceCoordinator = new SingleInstanceCoordinator();

        if (!instanceCoordinator.IsFirstInstance)
        {
            instanceCoordinator.ShowExistingInstance();
            return;
        }

        ApplicationConfiguration.Initialize();

        try
        {
            using var context = new TrayApplicationContext(instanceCoordinator);
            Application.Run(context);
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Приложение не удалось запустить.\n\n{exception.Message}",
                "WindowShot",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
