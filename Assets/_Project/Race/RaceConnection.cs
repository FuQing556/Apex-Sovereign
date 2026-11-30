using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Apex {
[Serializable] public sealed class RaceEndpoint { public string host,pin; public int port; }
[Serializable] public sealed class RaceSeat {
    public string name,car;
    public int skin,slot,role,diff,wheel;
    public bool full,reviewing;
}
[Serializable] public sealed class NetCarFrame {
    public Vector3 position,velocity,angular;
    public Quaternion rotation;
    public Quaternion[] tyres;
    public WheelPresentation[] wheels;
    public int resetGeneration;
    public float speed,forward,rpm,beta,steer;
    public int gear;
    public bool reverse,manual,brakeLights;
}
[Serializable] public struct RaceScore {
    public float progress,finish;
    public int passed,next;
}
[Serializable] public struct WheelPresentation {
    // Hub and road normal in chassis space. Depth is measured from the visual hub.
    public Vector3 hub,normal;
    public float depth,steer,slip,load;
    public RoadCover cover;
}
[Serializable] public sealed class FriendContact { public string name,relation; public bool online,available; public int unread; }
[Serializable] public sealed class RoomInvite { public string name,room; }
[Serializable] public sealed class ChatLine { public long id; public string name,body; }
[Serializable] public sealed class ResultDriver { public string name,car; public float elapsed; public bool retired; }
[Serializable] public sealed class RecentRace { public string track; public ResultDriver[] drivers; }
[Serializable] public sealed class RaceMessage {
    public ResultDriver[] board;
    public RecentRace[] races;
    public int revision;
    public FriendContact[] contacts;
    public RoomInvite[] invites;
    public ChatLine[] lines;
    public string body;
    public long before;
    public bool more;
    public string kind,action,note,name,password,room,track,owner,car,field;
    public int version,seat,skin,diff,wheel,sequence,bots,delta;
    public bool full;
    public float elapsed;
    public RaceSeat[] seats;
    public NetCarFrame[] cars;
    public NetCarFrame vehicle;
    public RaceScore[] scores;
}

// One reader and one writer so a stalled network cannot block Unity's main thread.
public sealed class RaceConnection : IDisposable {
    readonly TcpClient socket=new TcpClient();
    readonly ConcurrentQueue<string> inbox=new ConcurrentQueue<string>();
    readonly BlockingCollection<string> outbox=new BlockingCollection<string>(64);
    readonly string pin;
    int ended;
    public RaceConnection(string host,int port,string certificatePin){
        pin=certificatePin;
        new Thread(()=>Run(host,port)){IsBackground=true,Name="Apex race connection"}.Start();
    }
    bool Trust(object sender,X509Certificate certificate,X509Chain chain,SslPolicyErrors errors){
        if(certificate==null || string.IsNullOrEmpty(pin))return false;
        using var sha=SHA256.Create();
        var actual=BitConverter.ToString(sha.ComputeHash(certificate.GetRawCertData())).Replace("-","");
        return string.Equals(actual,pin,StringComparison.OrdinalIgnoreCase);
    }
    void Run(string host,int port){
        try{
            var pending=socket.BeginConnect(host,port,null,null);
            using(var wait=pending.AsyncWaitHandle)if(!wait.WaitOne(5000))throw new TimeoutException();
            socket.EndConnect(pending);socket.NoDelay=true;
            using var tls=new SslStream(socket.GetStream(),false,Trust);
            tls.ReadTimeout=25000;tls.WriteTimeout=5000;
            tls.AuthenticateAsClient(host,null,SslProtocols.Tls12,false);
            using var reader=new StreamReader(tls,new UTF8Encoding(false,true),false,8192,true);
            new Thread(()=>Write(tls)){IsBackground=true,Name="Apex race sender"}.Start();
            string line;
            while((line=reader.ReadLine())!=null){
                if(line.Length>32768 || inbox.Count>128)throw new IOException();
                inbox.Enqueue(line);
            }
            Close("服务器已断开");
        }catch(AuthenticationException){Close("服务器证书与游戏不匹配");}
        catch(Exception){Close("服务器暂时无法连接");}
    }
    void Write(Stream stream){
        try{
            using var writer=new StreamWriter(stream,new UTF8Encoding(false),8192,true){NewLine="\n",AutoFlush=true};
            foreach(var line in outbox.GetConsumingEnumerable())writer.WriteLine(line);
        }catch(Exception){Close("连接中断");}
    }
    public bool Send(RaceMessage msg){
        if(Volatile.Read(ref ended)!=0)return false;
        try{if(outbox.TryAdd(JsonUtility.ToJson(msg)))return true;}catch(InvalidOperationException){}
        Close("网络拥塞，已断开");return false;
    }
    public bool Poll(out RaceMessage message){
        message=null;if(!inbox.TryDequeue(out var line))return false;
        message=JsonUtility.FromJson<RaceMessage>(line);return true;
    }
    void Close(string reason){
        if(Interlocked.Exchange(ref ended,1)!=0)return;
        outbox.CompleteAdding();socket.Close();
        inbox.Enqueue("{\"kind\":\"closed\",\"note\":\""+reason+"\"}");
    }
    public void Dispose()=>Close("已断开连接");
}
}
