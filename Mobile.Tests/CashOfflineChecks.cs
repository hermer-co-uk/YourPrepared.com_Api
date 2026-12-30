using System.Security.Cryptography;
using System.Text.Json;
using Prepper;
using PrepperApiModels;
internal static class CashOfflineChecks
{
    public static async Task Run(AppConnection connection, ServerState server, string first, string second)
    {
        var directory=Path.Combine(Path.GetTempPath(),"yourprepared-cash-test-"+Guid.NewGuid().ToString("N"));
        const string pin="573829";const string hint="offline fixture secret place";const string id="stash-fixture";
        var envelope=CashHintProtection.Seal(pin,hint,id);
        Check(CashHintProtection.Open(pin,envelope,id)==hint,"Protected hints decrypt offline with the correct PIN.");
        foreach(var invalid in new[]{(Pin:"111111",Id:id),(Pin:pin,Id:"different-stash")})
        {try{CashHintProtection.Open(invalid.Pin,envelope,invalid.Id);throw new Exception("Invalid PIN or stash accepted");}catch(CryptographicException){Check(true,"Incorrect PINs and substituted stash envelopes fail authentication.");}}
        try
        {
            await connection.SelectAsync(first);
            var cash=new CashClient(connection,directory);
            server.Cash=new([new("GBP",100m)],[new(id,"GBP",100m,true,envelope)],true,true,true);
            await cash.LoadAsync();server.CashOffline=true;
            var offline=await cash.LoadAsync();
            Check(offline.Offline&&offline.Overview.CanViewLocations&&!offline.Overview.CanManageCash,"Offline cash keeps previously synced location grants but disables server balance changes.");
            Check((await cash.RevealAsync(id,pin)).Hint==hint,"Cash client unlocks a synced protected hint when the API is unreachable.");
            Check(Directory.GetFiles(directory).All(file=>!File.ReadAllText(file).Contains(hint)&&!File.ReadAllText(file).Contains(pin)),"Phone cash cache contains neither plaintext hints nor PINs.");
            cash.Lock();var version=cash.LockVersion;cash.Lock();Check(cash.LockVersion>version,"Background locking invalidates in-flight hint reveals.");
            for(var i=0;i<5;i++)try{await cash.RevealAsync(id,"111111");throw new Exception("Wrong PIN accepted");}catch(PrepperApiException){}
            var relaunched=new CashClient(connection,directory);
            try{await relaunched.RevealAsync(id,pin);throw new Exception("Offline lockout lost on relaunch");}catch(InvalidOperationException e)when(e.Message.Contains("five minutes")){Check(true,"Offline PIN attempt limits survive app relaunch.");}
            await connection.SelectAsync(second);
            try{await cash.RevealAsync(id,pin);throw new Exception("Another connection read the saved hint");}catch(IOException){Check(true,"Cash envelopes cannot cross saved connections.");}
            await connection.SelectAsync(first);server.CashOffline=false;
            server.Cash=new([new("GBP",100m)],[],false,false,false);await cash.LoadAsync();server.CashOffline=true;
            try{await cash.RevealAsync(id,pin);throw new Exception("Revoked grant stayed cached");}catch(InvalidOperationException){Check(true,"A synced permission revocation removes offline hint access.");}
        }
        finally
        {
            server.CashOffline=false;await connection.SelectAsync(first);
            if(!Path.GetFullPath(directory).StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(directory).StartsWith("yourprepared-cash-test-"))throw new Exception("Unsafe fixture cleanup.");
            if(Directory.Exists(directory))Directory.Delete(directory,true);
        }
    }
    private static void Check(bool value,string message){if(!value)throw new Exception(message);Console.WriteLine("PASS: "+message);}
}
