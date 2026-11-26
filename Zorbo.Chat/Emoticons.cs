using System.Collections.ObjectModel;

namespace Zorbo.Chat
{
    public class Emoticon
    {
        public string Key { get; set; }

        public string Image { get; set; }

        public List<string> Names { get; set; }

        public Emoticon() {
            Names = [];
        }

        public Emoticon(string key, string file)
            : this() {
            Key = key;
            Image = file;
        }

        public Emoticon(string key, string file, params string[] names)
            : this() {
            Key = key;
            Image = file;
            Names.AddRange(names);
        }

        public override string ToString() {
            return Key;
        }
    }

    public static class Emoticons
    {
        static readonly List<Emoticon> images;
        static readonly ReadOnlyCollection<Emoticon> imagesRO;

        public static ReadOnlyCollection<Emoticon> Images {
            get { return imagesRO; }
        }

        public static Emoticon Get(string key) {
            foreach (var emote in images)
                if (emote.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                    return emote;
            return null;
        }

        public static string GetURI(string key) {
            foreach (var emote in images)
                if (emote.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                    return "_content/Zorbo.UI.Shared/" + emote.Image;
            return null;
        }

        static Emoticons() {
            images = [
                new Emoticon(":)", "img/emotes/smile.gif", "happy"),
                new Emoticon(":-)", "img/emotes/smile.gif", "happy"),
                new Emoticon(":D", "img/emotes/grin.gif", "toothy grin"),
                new Emoticon(":-D", "img/emotes/grin.gif", "toothy grin"),
                new Emoticon(";)", "img/emotes/wink.gif", "wink"),
                new Emoticon(";-)", "img/emotes/wink.gif", "wink"),
                new Emoticon(":O", "img/emotes/omg.gif", "surprised"),
                new Emoticon(":-O", "img/emotes/omg.gif", "surprised"),
                new Emoticon(":P", "img/emotes/tongue.gif", "tongue"),
                new Emoticon(":-P", "img/emotes/tongue.gif", "tongue"),
                new Emoticon("(H)", "img/emotes/shades.gif", "cool guy"),
                new Emoticon(":@", "img/emotes/angry.gif", "angry"),
                new Emoticon(":-@", "img/emotes/angry.gif", "angry"),
                new Emoticon(":$", "img/emotes/blush.gif", "embarrassed"),
                new Emoticon(":-$", "img/emotes/blush.gif", "embarrassed"),
                new Emoticon(":S", "img/emotes/confused.gif", "confused"),
                new Emoticon(":-S", "img/emotes/confused.gif", "confused"),
                new Emoticon(":(", "img/emotes/sad.gif", "sad"),
                new Emoticon(":-(", "img/emotes/sad.gif", "sad"),
                new Emoticon(":'(", "img/emotes/cry.gif", "crying"),
                new Emoticon(":|", "img/emotes/what.gif", "blank stare"),
                new Emoticon(":-|", "img/emotes/what.gif", "blank stare"),
                new Emoticon(":#", "img/emotes/sealed.gif", "lip sealed"),
                new Emoticon(":-#", "img/emotes/sealed.gif", "lip sealed"),
                new Emoticon("8O|", "img/emotes/snarl.gif", "snarling"),
                new Emoticon("8-|", "img/emotes/nerd.gif", "nerdy"),
                new Emoticon("^O)", "img/emotes/sarcastic.gif", "sarcastic"),
                new Emoticon(":-*", "img/emotes/secret.gif", "secret"),
                new Emoticon(":^)", "img/emotes/idk.gif", "not sure"),
                new Emoticon("*-)", "img/emotes/think.gif", "thinking"),
                new Emoticon("+O(", "img/emotes/puke.gif", "sick"),
                new Emoticon("<O)", "img/emotes/party.gif", "party"),
                new Emoticon("8-)", "img/emotes/eyeroll.gif", "eye roll"),
                new Emoticon("|-)", "img/emotes/tired.gif", "tired"),
                new Emoticon("(6)", "img/emotes/devil.gif", "devil"),
                new Emoticon("(A)", "img/emotes/angel.gif", "angel"),
                new Emoticon("(L)", "img/emotes/heart.gif", "heart"),
                new Emoticon("(U)", "img/emotes/broken.gif", "broken heart"),
                new Emoticon("(M)", "img/emotes/messenger.gif", "messenger"),
                new Emoticon("(@)", "img/emotes/cat.gif", "cat"),
                new Emoticon("(&)", "img/emotes/dog.gif", "dog"),
                new Emoticon("(S)", "img/emotes/moon.gif", "moon"),
                new Emoticon("(*)", "img/emotes/star.gif", "star"),
                new Emoticon("(~)", "img/emotes/film.gif", "film"),
                new Emoticon("(E)", "img/emotes/envelope.gif", "envelope"),
                new Emoticon("(8)", "img/emotes/note.gif", "music note"),
                new Emoticon("(F)", "img/emotes/rose.gif", "rose"),
                new Emoticon("(W)", "img/emotes/wilted.gif", "wilted rose"),
                new Emoticon("(O)", "img/emotes/clock.gif", "clock"),
                new Emoticon("(K)", "img/emotes/kiss.gif", "kiss"),
                new Emoticon("(G)", "img/emotes/present.gif", "gift"),
                new Emoticon("(^)", "img/emotes/cake.gif", "cake"),
                new Emoticon("(P)", "img/emotes/camera.gif", "camera"),
                new Emoticon("(I)", "img/emotes/lightbulb.gif", "lightbulb"),
                new Emoticon("(C)", "img/emotes/coffee.gif", "coffee"),
                new Emoticon("(T)", "img/emotes/phone.gif", "phone"),
                new Emoticon("({)", "img/emotes/guy_hug.gif", "guy hug"),
                new Emoticon("(})", "img/emotes/girl_hug.gif", "girl hug"),
                new Emoticon("(B)", "img/emotes/beer.gif", "beer"),
                new Emoticon("(D)", "img/emotes/martini.gif", "martini"),
                new Emoticon("(Z)", "img/emotes/guy.gif", "guy"),
                new Emoticon("(X)", "img/emotes/girl.gif", "girl"),
                new Emoticon("(Y)", "img/emotes/thumbs_up.gif", "thumbs up"),
                new Emoticon("(N)", "img/emotes/thumbs_down.gif", "thumbs down"),
                new Emoticon(":[", "img/emotes/bat.gif", "bat"),
                new Emoticon(":-[", "img/emotes/bat.gif", "bat"),
                new Emoticon("(MO)", "img/emotes/coins.gif", "coins"),
                new Emoticon("(BAH)", "img/emotes/sheep.gif", "sheep"),
                new Emoticon("(ST)", "img/emotes/rain.gif", "rain"),
                new Emoticon("(LI)", "img/emotes/storm.gif", "storm"),
                new Emoticon("(SN)", "img/emotes/snail.gif", "snail"),
                new Emoticon("(PL)", "img/emotes/dishes.gif", "dishes"),
                new Emoticon("(||)", "img/emotes/chopsticks.gif", "chopsticks"),
                new Emoticon("(PI)", "img/emotes/pizza.gif", "pizza"),
                new Emoticon("(SO)", "img/emotes/soccer.gif", "football"),
                new Emoticon("(AU)", "img/emotes/car.gif", "car"),
                new Emoticon("(AP)", "img/emotes/airplane.gif", "airplane"),
                new Emoticon("(UM)", "img/emotes/umbrella.gif", "umbrella"),
                new Emoticon("(IP)", "img/emotes/paradise.gif", "paradise"),
                new Emoticon("(CO)", "img/emotes/computer.gif", "computer"),
                new Emoticon("(MP)", "img/emotes/cellphone.gif", "cellphone")
            ];
            imagesRO = new ReadOnlyCollection<Emoticon>(images);
        }
    }
}
