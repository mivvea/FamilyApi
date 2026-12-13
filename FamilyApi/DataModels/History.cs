namespace FamilyApi.DataModels
{
    public class History : BaseItem
    {
        public DateTime DateStart { get; set; }      
        public DateTime DateEnd { get; set; }
        public string? Type { get; set; }
    }
}
