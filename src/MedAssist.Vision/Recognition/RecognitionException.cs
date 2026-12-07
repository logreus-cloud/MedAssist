namespace MedAssist.Vision.Recognition;

public sealed class RecognitionException : Exception
{
    public RecognitionException(string message)
        : base(message)
    {
    }

    public RecognitionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
