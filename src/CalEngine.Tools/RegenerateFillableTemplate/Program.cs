using CalEngine.Infrastructure.Pdf;

public static class Program
{
    public static int Main(string[] args)
    {
        var repoRoot = FindRepoRoot();
        if (repoRoot is null)
        {
            Console.Error.WriteLine("Unable to locate repository root.");
            return 1;
        }

        var flatTemplatePath = Path.Combine(repoRoot, "src", "Memcal.Api", "data", "templates", "f6765.pdf");
        if (!File.Exists(flatTemplatePath))
        {
            Console.Error.WriteLine($"Source template not found: {flatTemplatePath}");
            return 1;
        }

        var outputPath = Path.Combine(repoRoot, "src", "Memcal.Api", "data", "templates", "fillable_f6765.pdf");

        try
        {
            var pdfService = new PdfService();
            var flatPdfBytes = File.ReadAllBytes(flatTemplatePath);
            var fieldPositions = PdfService.GetForm6765FieldPositions();

            Console.WriteLine($"Adding {fieldPositions.Count} form fields to template...");

            var fillablePdfBytes = pdfService.CreateFillablePdf(flatPdfBytes, fieldPositions);

            File.WriteAllBytes(outputPath, fillablePdfBytes);

            Console.WriteLine($"Successfully created fillable template: {outputPath}");
            Console.WriteLine($"File size: {fillablePdfBytes.Length:N0} bytes");

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed to regenerate fillable template: {ex.Message}");
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }

    private static string? FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, "src", "Memcal.Api")))
                return current.FullName;
            current = current.Parent;
        }
        return null;
    }
}
