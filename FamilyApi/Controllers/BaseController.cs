using FamilyApi.DataModels;
using FamilyApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;

namespace FamilyApi.Controllers
{
    [ApiController]
    [Route("[controller]")]
    [Authorize]
    public class BaseController<T> : ControllerBase where T : BaseItem
    {
        protected readonly IMongoCollection<T> _collection;
        private readonly GroupAccess _access;
        private readonly IMongoDatabase _database;

        public BaseController(IMongoDatabase database, string collectionName)
        {
            _collection = database.GetCollection<T>(collectionName);
            _access = new GroupAccess(database);
            _database = database;
        }

        // Items added by me or by someone who shares a group with me
        protected async Task<FilterDefinition<T>> VisibleAsync()
        {
            var names = await _access.VisibleNamesAsync(User);
            return Builders<T>.Filter.In(x => x.AddedBy, names);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var items = await _collection.Find(await VisibleAsync()).ToListAsync();
            return Ok(items);
        }

        [HttpGet("my")]
        public async Task<IActionResult> GetMy()
        {
            var me = await _access.CurrentUserAsync(User);
            if (me == null)
                return Unauthorized();

            var filter = Builders<T>.Filter.Eq(x => x.AddedBy, me.Name);
            var items = await _collection.Find(filter).ToListAsync();

            return Ok(items);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] T item)
        {
            var me = await _access.CurrentUserAsync(User);
            if (me == null)
                return Unauthorized();

            item.AddedBy = me.Name;
            await _collection.InsertOneAsync(item);

            return Ok(item);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            var filter = Builders<T>.Filter.Eq(x => x.Id, id) & await VisibleAsync();
            var existingItem = await _collection.Find(filter).FirstOrDefaultAsync();

            if (existingItem == null)
                return NotFound();

            var result = await _collection.DeleteOneAsync(filter);
            if (result.DeletedCount == 0)
                return NotFound();

            await UploadStore.DeleteIfUnusedAsync(_database, existingItem.Photo);

            return Ok();
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Edit(string id, [FromBody] T updatedItem)
        {
            var filter = Builders<T>.Filter.Eq(x => x.Id, id) & await VisibleAsync();
            var existingItem = await _collection.Find(filter).FirstOrDefaultAsync();

            if (existingItem == null)
                return NotFound();

            updatedItem.Id = existingItem.Id;
            updatedItem.AddedBy = existingItem.AddedBy;

            await _collection.ReplaceOneAsync(filter, updatedItem);

            // The old file goes only if the photo changed and nothing else uses it
            if (existingItem.Photo != updatedItem.Photo)
                await UploadStore.DeleteIfUnusedAsync(_database, existingItem.Photo);

            return Ok(updatedItem);
        }

        [HttpGet("random")]
        public async Task<IActionResult> Random()
        {
            var item = await _collection.Aggregate()
                .Match(await VisibleAsync())
                .AppendStage<T>(new BsonDocument("$sample", new BsonDocument("size", 1)))
                .FirstOrDefaultAsync();

            return Ok(item);
        }
    }
}
