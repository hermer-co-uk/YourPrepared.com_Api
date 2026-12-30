using MongoDB.Bson;
using MongoDB.Driver;

// Remove the retired field on startup; do not infer an age group for existing people.
internal sealed class PersonProfileMigration(IMongoClient mongo) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        var people = mongo.GetDatabase("prepper").GetCollection<BsonDocument>("people");
        await people.UpdateManyAsync(Builders<BsonDocument>.Filter.Exists("DateOfBirth"),
            Builders<BsonDocument>.Update.Unset("DateOfBirth"), cancellationToken: ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
