using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    public static class RoundClientIdentity
    {
        private static string seed;
        public static string CurrentToken => TokenForProfile(ResolveProfile(Environment.GetCommandLineArgs(),Application.isEditor));

        public static string ResolveProfile(string[] arguments,bool editor)
        {
            string explicitProfile=Argument(arguments,"-mumiProfile");
            if(!string.IsNullOrWhiteSpace(explicitProfile))return "profile:"+explicitProfile;
            // Multiplayer Play Mode 2.0 supplies -name Player1/Player2/Player3/Player4.
            string instanceName=Argument(arguments,"-name");
            if(!string.IsNullOrWhiteSpace(instanceName))return "instance:"+instanceName;
            return editor?"editor:main":"standalone:default";
        }
        private static string Argument(string[] args,string key)
        {
            for(int i=0;i<args.Length;i++)
            {
                if(string.Equals(args[i],key,StringComparison.OrdinalIgnoreCase) && i+1<args.Length && !args[i+1].StartsWith("-"))return args[i+1].Trim();
                if(args[i].StartsWith(key+"=",StringComparison.OrdinalIgnoreCase))return args[i].Substring(key.Length+1).Trim();
            }
            return null;
        }
        public static string TokenForProfile(string profile)
        {
            if(seed==null)
            {
                seed=PlayerPrefs.GetString("Mumi.ReconnectToken","");
                if(seed.Length!=32){seed=Guid.NewGuid().ToString("N");PlayerPrefs.SetString("Mumi.ReconnectToken",seed);}
            }
            return DeriveToken(seed,profile);
        }
        public static string DeriveToken(string installationSeed,string profile)
        {
            using(var hash=SHA256.Create())
            {
                byte[] bytes=hash.ComputeHash(Encoding.UTF8.GetBytes(installationSeed+"\nMumi.Round.Client.v2\n"+profile));
                var token=new StringBuilder(32);for(int i=0;i<16;i++)token.Append(bytes[i].ToString("x2"));return token.ToString();
            }
        }
    }
}
