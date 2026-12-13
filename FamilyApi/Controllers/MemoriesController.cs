using FamilyApi.DataModels;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace FamilyApi.Controllers
{
    [Route("[controller]")]
    public class MemoriesController(IMongoDatabase db) : BaseController<Memory>(db, "memories")
    {
        [HttpGet("year/{year:int}")]
        public async Task<IActionResult> GetByYear(int year)
        {
            var from = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var to = from.AddYears(1);
            var items = await _collection
                .Find(m => m.Date >= from && m.Date < to)
                .SortBy(m => m.Date)
                .ToListAsync();
            return Ok(items);
        }
    }
}
