using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using MongoDB.Bson;
using MongoDB.Driver;

internal sealed class MongoDataProtectionRepository(IMongoClient mongo) : IXmlRepository
{
    private readonly IMongoCollection<BsonDocument> _keys =
        mongo.GetDatabase("prepper").GetCollection<BsonDocument>("dataProtectionKeys");

    public IReadOnlyCollection<XElement> GetAllElements() =>
        _keys.Find(FilterDefinition<BsonDocument>.Empty).ToList()
            .Select(document => XElement.Parse(document["Xml"].AsString)).ToArray();

    public void StoreElement(XElement element, string friendlyName) =>
        _keys.InsertOne(new BsonDocument
        {
            { "_id", Guid.NewGuid().ToString("N") },
            { "FriendlyName", friendlyName },
            { "Xml", element.ToString(SaveOptions.DisableFormatting) }
        });
}
