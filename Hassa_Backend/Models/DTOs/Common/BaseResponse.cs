namespace Hassa_Backend.Models.DTOs.Common
{
    public class BaseResponse<T>
    {
        public int StateCode { get; set; }
        public bool IsSuccess { get; set; }
        public string? Message { get; set; }
        public T? Data { get; set; }

        public static BaseResponse<T> Success(T data, string? message = null, int stateCode = 200)
        {
            return new BaseResponse<T>
            {
                StateCode = stateCode,
                IsSuccess = true,
                Message = message,
                Data = data
            };
        }

        public static BaseResponse<T> Fail(string message, int stateCode = 400)
        {
            return new BaseResponse<T>
            {
                StateCode = stateCode,
                IsSuccess = false,
                Message = message,
                Data = default
            };
        }
    }
}
