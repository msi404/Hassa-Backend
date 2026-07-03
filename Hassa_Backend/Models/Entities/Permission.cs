namespace Hassa_Backend.Models.Entities
{
    public class Permission : BaseEntity
    {
        #region Functional
        public string SubjectName { get; set; }
        public string ActionName { get; set; }
        public string FullName { get; set; }
        #endregion
    }
}
