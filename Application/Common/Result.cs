namespace Application.Common
{
    public class Result<T>
    {
        public bool IsSuccess { get; }
        public T Data { get; }
        public string ErrorMessage { get; }
        public List<string> Errors { get; }

        private Result(bool isSuccess, T data, string errorMessage, List<string> errors = null)
        {
            IsSuccess = isSuccess;
            Data = data;
            ErrorMessage = errorMessage;
            Errors = errors ?? new List<string>();
        }

        public static Result<T> Success(T data) => new(true, data, null);

        public static Result<T> Failure(string errorMessage) =>
            new(false, default, errorMessage);

        public static Result<T> Failure(List<string> errors) =>
            new(false, default, string.Join("; ", errors), errors);
    }

}
