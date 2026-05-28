namespace WebSol.Domain.Services;

public class ReportDomainService
{
    public bool CanGenerateReport(string reportType)
    {
        return !string.IsNullOrEmpty(reportType);
    }
}