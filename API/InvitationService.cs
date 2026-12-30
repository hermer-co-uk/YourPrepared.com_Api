using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

internal sealed class InvitationService(IMongoClient mongo, ServerConfigurationStore settings, UserManager<LocalUser> users)
{
    private IMongoDatabase Database => mongo.GetDatabase("prepper");
    private IMongoCollection<BsonDocument> Invitations => Database.GetCollection<BsonDocument>("invitations");
    private async Task<ServerConfiguration> ServerAsync(CancellationToken ct)
    {
        var server = await settings.ReadAsync(ct);
        if (!server.SetupCompleted || string.IsNullOrEmpty(server.PublicUrl) || server.HouseholdMode != "single")
            throw new InvalidOperationException("Administrator invitations are available only on a configured single-household server.");
        return server;
    }
    public async Task<InvitationChoices> ChoicesAsync(CancellationToken ct)
    {
        await ServerAsync(ct);
        var households = await Database.GetCollection<Household>("households").Find(FilterDefinition<Household>.Empty).ToListAsync(ct);
        var vehicles = await Database.GetCollection<HouseholdVehicle>("vehicles").Find(FilterDefinition<HouseholdVehicle>.Empty).ToListAsync(ct);
        return new(households.Select(value => new InvitationOption(value.Id, value.Name)).ToArray(),
            vehicles.Select(value => new InvitationOption(value.Id, value.Name, value.HouseholdId)).ToArray());
    }
    public async Task<CreatedInvitation> CreateAsync(CreateInvitationRequest request, CancellationToken ct)
    {
        var server = await ServerAsync(ct);
        if (!Validator.TryValidateObject(request, new ValidationContext(request), [], true) || string.IsNullOrWhiteSpace(request.Name)
            || request.Role is not (HouseholdRoles.FullControl or HouseholdRoles.ReadOnly or HouseholdRoles.StashConsumer)
            || request.HouseholdIds is null || request.VehicleIds is null || request.HouseholdIds.Length > 100 || request.VehicleIds.Length > 100
) throw new ArgumentException("Enter a name, valid details and one of the offered permission levels.");
        var choices = await ChoicesAsync(ct);
        var householdIds = request.HouseholdIds.Distinct().ToArray();
        var vehicleIds = request.VehicleIds.Distinct().ToArray();
        if (householdIds.Any(id => !choices.Households.Any(value => value.Id == id))
            || vehicleIds.Any(id => !choices.Vehicles.Any(value => value.Id == id && householdIds.Contains(value.HouseholdId))))
            throw new ArgumentException("Choose existing households and vehicles belonging to those households.");
        if (choices.Households.Length == 0 && request.Role != HouseholdRoles.FullControl)
            throw new ArgumentException("The first app user needs Full Control to set up the household.");
        if (choices.Households.Length > 0 && householdIds.Length == 0)
            throw new ArgumentException("Select a household for this person.");
        var user = new LocalUser { Id = Guid.NewGuid().ToString("D"), UserName = "person-" + Guid.NewGuid().ToString("N"),
            IsServerAdministrator = false, CanCreateHousehold = choices.Households.Length == 0 && request.Role == HouseholdRoles.FullControl };
        var created = await users.CreateAsync(user);
        if (!created.Succeeded) throw new InvalidOperationException("Could not create the app identity. Try again.");
        await Database.GetCollection<PersonProfile>("people").InsertOneAsync(new PersonProfile(user.Id,
            request.Name.Trim(), request.Nickname?.Trim(), request.AgeGroup, request.Role, householdIds, vehicleIds, DateTime.UtcNow), cancellationToken: ct);
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var expiry = DateTime.UtcNow.AddDays(7);
        await Invitations.InsertOneAsync(new BsonDocument { { "_id", Hash(token) }, { "UserId", user.Id },
            { "ExpiresAtUtc", expiry }, { "Redeemed", false }, { "CreatedAtUtc", DateTime.UtcNow } }, cancellationToken: ct);
        var link = "yourprepared://join?server=" + Uri.EscapeDataString(server.PublicUrl!) + "&token=" + token;
        return new(user.Id, request.Name.Trim(), link, expiry);
    }
    public async Task<InvitationPreview?> PreviewAsync(string? token, CancellationToken ct)
    {
        await ServerAsync(ct);
        if (string.IsNullOrEmpty(token) || token.Length != 43) return null;
        var invitation = await Invitations.Find(new BsonDocument { { "_id", Hash(token) }, { "Redeemed", false },
            { "ExpiresAtUtc", new BsonDocument("$gt", DateTime.UtcNow) } }).FirstOrDefaultAsync(ct);
        if (invitation is null) return null;
        var person = await Database.GetCollection<PersonProfile>("people").Find(value => value.Id == invitation["UserId"].AsString).FirstOrDefaultAsync(ct);
        if (person is null) return null;
        var households = await Database.GetCollection<Household>("households").Find(value => person.HouseholdIds.Contains(value.Id)).ToListAsync(ct);
        return new(person.Nickname ?? person.Name, person.Role, households.Select(value => value.Name).ToArray());
    }
    public async Task<LocalUser?> RedeemAsync(string? token, CancellationToken ct)
    {
        await ServerAsync(ct);
        if (string.IsNullOrEmpty(token) || token.Length != 43) return null;
        var filter = new BsonDocument { { "_id", Hash(token) }, { "Redeemed", false }, { "ExpiresAtUtc", new BsonDocument("$gt", DateTime.UtcNow) } };
        var invitation = await Invitations.Find(filter).FirstOrDefaultAsync(ct);
        if (invitation is null) return null;
        var user = await users.FindByIdAsync(invitation["UserId"].AsString);
        var person = await Database.GetCollection<PersonProfile>("people").Find(value => value.Id == invitation["UserId"].AsString).FirstOrDefaultAsync(ct);
        if (user is null || person is null) return null;
        // Membership preparation is idempotent. The final atomic claim ensures only one caller receives a session.
        foreach (var householdId in person.HouseholdIds)
            await Database.GetCollection<Household>("households").UpdateOneAsync(value => value.Id == householdId,
                Builders<Household>.Update.AddToSet(value => value.Members, new HouseholdMembership(user.Id, person.Role)), cancellationToken: ct);
        var claimed = await Invitations.FindOneAndUpdateAsync(filter,
            new BsonDocument("$set", new BsonDocument { { "Redeemed", true }, { "RedeemedAtUtc", DateTime.UtcNow } }), cancellationToken: ct);
        return claimed is null ? null : user;
    }
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}