using System;
using System.Globalization;
using System.Threading.Tasks;

namespace SDRLink
{
    // Essai du couplage du volume (1.82), copie isolée seulement : SDRLINK_DATA + SDRLINK_TEST_VOL = adresses séparées par
    // des « ; ». Chaque page est ouverte (à lancer avec WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--mute-audio : rien d'audible),
    // puis : curseur SDRLink à 30 %, à 100 %, curseur de la page bougé « par l'utilisateur » (60 %), puis remis par la page
    // seule (sans geste, comme ses cookies) ; à chaque étape : valeur du curseur de la page, curseur SDRLink, niveau du son
    // produit par la page (avant le gain de SDRLink).
    public partial class MainForm
    {
        static readonly string testVol = Environment.GetEnvironmentVariable("SDRLINK_DATA") != null
            ? Environment.GetEnvironmentVariable("SDRLINK_TEST_VOL") : null;
        bool testVolStarted;

        const string TestVolProbe = @"(function(){var L=window.__sdrlink;if(!L)return 'pas de pont';var c=L.volCtl(),rms=-1;
for(var i=0;i<L.ctxs.length;i++){var a=L.ctxs[i].__sdrlinkWatch;if(a){a.getFloatTimeDomainData(a.buf);var s=0;for(var j=0;j<a.buf.length;j++)s+=a.buf[j]*a.buf[j];rms=Math.max(rms,Math.sqrt(s/a.buf.length));}}
var g=L.gains.length?L.gains[0].gain.value:-1;
var u='';try{if(window.UberSDR){u=' uber.audio='+JSON.stringify(UberSDR.state('audio'));}}catch(e){u=' uber='+e;}
try{u+=' fmt='+(JSON.parse(localStorage.getItem('ubersdr.v2.radio')||'{}').audioFormat)+' nav='+performance.getEntriesByType('navigation')[0].type+' ll='+window.__sdrlinkLossless;}catch(e){}
return u+' type='+(c?c.k:'aucun curseur')+' page='+(c?c.get():'-')+' (gain '+(c?c.pct(c.get()):'-')+' %) lié='+L.volLinked+' gainSDRLink='+g.toFixed(2)+' son='+(rms<0?'aucun':(20*Math.log(Math.max(rms,1e-9))/Math.LN10).toFixed(1)+' dBFS')+' ctx='+L.ctxs.map(function(x){return x.state;}).join(',');})()";

        async void TestVolume()
        {
            if (testVol == null || testVolStarted) return;
            testVolStarted = true;
            foreach (string url in testVol.Split(';'))
            {
                if (url.Trim() == "") continue;
                Log.Write("Essai volume : ===== " + url);
                Navigate(url.Trim());
                await Task.Delay(25000);
                await TestVolLog("ouverture (SDRLink " + trkVolume.Value + " %)");
                trkVolume.Value = 30; await Task.Delay(3000); await TestVolLog("SDRLink à 30 %");
                trkVolume.Value = 100; await Task.Delay(3000); await TestVolLog("SDRLink à 100 %");
                await Js("var L=__sdrlink,c=L.volCtl();if(c){L.userAt=Date.now();c.put(c.find(0.6));}");
                await Task.Delay(2000); await TestVolLog("page bougée par l'utilisateur vers 60 %");
                await Js("var L=__sdrlink,c=L.volCtl();if(c){L.userAt=0;c.put(c.find(0.2));}");
                await Task.Delay(2000); await TestVolLog("page changée seule vers 20 % (doit revenir)");
                trkVolume.Value = 0; await Task.Delay(2000); await TestVolLog("SDRLink à 0 %");
                trkVolume.Value = 27; await Task.Delay(2000); await TestVolLog("SDRLink à 27 %");
            }
            Log.Write("Essai volume : fin");
        }

        async Task<string> Js(string s)
        {
            try { return await web.CoreWebView2.ExecuteScriptAsync(s); } catch (Exception ex) { return ex.Message; }
        }

        async Task TestVolLog(string step)
        {
            string r = await Js(TestVolProbe);
            Log.Write("Essai volume : " + step + " -> SDRLink " + trkVolume.Value.ToString(CultureInfo.InvariantCulture) + " % ; " + r);
        }
    }
}
