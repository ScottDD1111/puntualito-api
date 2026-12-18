namespace CleanArchitecture.Application.AttendanceSummaries;

public class GenerateDailySummariesResult
{
    public bool IsSuccess { get; }
    public string ErrorMessage { get; }
    public int Count { get; }
    public DateOnly Date { get; }

    private GenerateDailySummariesResult(bool isSuccess, string errorMessage, int count, DateOnly date)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
        Count = count;
        Date = date;
    }

    public static GenerateDailySummariesResult Success(int count, DateOnly date)
    {
        return new GenerateDailySummariesResult(true, string.Empty, count, date);
    }

    public static GenerateDailySummariesResult Failure(string errorMessage)
    {
        return new GenerateDailySummariesResult(false, errorMessage, 0, default);
    }
}

public class RecalculateSummaryResult
{
    public bool IsSuccess { get; }
    public string ErrorMessage { get; }
    public AttendanceSummaryDto? Summary { get; }

    private RecalculateSummaryResult(bool isSuccess, string errorMessage, AttendanceSummaryDto? summary)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
        Summary = summary;
    }

    public static RecalculateSummaryResult Success(AttendanceSummaryDto summary)
    {
        return new RecalculateSummaryResult(true, string.Empty, summary);
    }

    public static RecalculateSummaryResult Failure(string errorMessage)
    {
        return new RecalculateSummaryResult(false, errorMessage, null);
    }
}
