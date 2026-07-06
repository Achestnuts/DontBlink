namespace DontBlink.App.Tests;

public sealed class MainWindowTests
{
    [Fact]
    public void Constructor_WhenApplicationResourcesAreLoaded_DoesNotThrow()
    {
        Exception? observedException = null;

        var thread = new Thread(
            () =>
            {
                try
                {
                    var application = new App();
                    application.InitializeComponent();

                    var window = new MainWindow();
                    window.Close();

                    application.Shutdown();
                }
                catch (Exception exception)
                {
                    observedException = exception;
                }
            });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(observedException);
    }
}
