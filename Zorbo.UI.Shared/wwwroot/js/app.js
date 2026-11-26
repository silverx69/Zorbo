(function () {

	const stripPat = '\u0003|\u0005|\u0006|\u0007|\u0009';
	const colorPat = '\\#[0-9a-fA-F]{6}(?:[0-9a-fA-F]{2})?';
	const linksPat = 'www\\.|https?://|ftps?://';
	const linkPat = '[a-z0-9.,_~()\'!*:;@+&=?/#%-]+';

	class ZorboApp {
		app = null;
		touch = {};
		linkRegex = null;
		stripRegex = null;
		colorRegex = null;
		topicRegex = null;
		fullRegex = null;
		resizeObserver = null;

		init(app) {
			this.app = app;
			var emo = this.emoteRegExp();
			this.linkRegex = new RegExp(linkPat, "gi");
			this.stripRegex = new RegExp(stripPat, 'gi');
			this.colorRegex = new RegExp(colorPat, 'gi');
			this.topicRegex = new RegExp(stripPat + '|' + emo, 'gi');
			this.fullRegex = new RegExp(stripPat + '|' + linksPat + '|' + emo, 'gi');
			this.resizeObserver = new ResizeObserver(this.onScreenResized);
			Coloris({
				alpha: true,
				format: 'hex',
				focusInput: false,
				selectInput: false,
				swatches: [
					'#FFFFFF',//white
					'#C0C0C0',//silver
					'#808080',//gray
					'#000000',//black
					'#00FFFF',//aqua
					'#0000FF',//blue
					'#000080',//navy
					'#008080',//teal
					'#008000',//green
					'#00FF00',//lime
					'#FFFF00',//yellow
					'#FFA500',//orange
					'#FF0000',//red
					'#800000',//maroon
					'#FF00FF',//fuchsia
					'#800080' //purple
				]
			});
		}

		addChannels(table, json) {
			var channels = JSON.parse(json);
			var obody = table.getElementsByTagName("tbody")[0];
			var body = document.createElement("tbody");
			for (let i = 0; i < channels.length; i++)
				this.addChannel(body, channels[i]);
			if (obody) table.removeChild(obody);
			table.appendChild(body);
		}

		addChannel(table, channel) {
			var row = document.createElement("tr");
			row.className = "channel";
			row.__channel__ = channel;
			row.ondblclick = function (e) { Zorbo.onChannelClick(row); };
			row.ontouchstart = function (e) { Zorbo.onChannelTouchStart(e); };
			row.ontouchend = function (e) { Zorbo.onChannelTouchEnded(e, row); }
			var name = document.createElement("td");
			name.className = "col name";
			name.title = channel.name;
			name.innerText = channel.name;
			row.appendChild(name);
			var topic = document.createElement("td");
			topic.className = "col topic";
			topic.title = this.stripText(channel.topic, this.fullRegex);
			row.appendChild(this.formatTopic(topic, channel.topic));
			table.appendChild(row);
		}

		onChannelClick(elem) {
			this.app.invokeMethod('joinChannel', JSON.stringify(elem.__channel__));
		}

		onChannelTouchStart(e) {
			this.touch.time = new Date().getTime();
			this.touch.start = e.touches[0];
		}

		onChannelTouchEnded(e, elem) {
			if (new Date().getTime() - Zorbo.touch.time < 1000) {
				let st = Zorbo.touch.start;
				let end = e.changedTouches[0];
				let dx = Math.pow(st.pageX - end.pageX, 2);
				let dy = Math.pow(st.pageY - end.pageY, 2);
				if (Math.round(Math.sqrt(dx + dy)) <= 30) {
					e.stopPropagation();
					e.preventDefault();
					this.onChannelClick(elem);
				}
			}
		}

		initScreen(elem) {
			if (elem)
				Zorbo.resizeObserver.observe(elem);
		}

		onScreenResized(entries) {
			for (let entry of entries)
				Zorbo.scrollToBottom(entry.target);
		}

		resizeInput(elem, reset) {
			if (elem) {
				elem.style.height = "";
				if (!reset)
					elem.style.height = elem.scrollHeight + "px";
			}
		}

		clearScreen(elem) {
			if (elem) elem.innerHTML = "";
		}

		scrollToBottom(elem) {
			if (elem && this.selectionLength(elem) == 0)
				elem.scrollTop = (elem.scrollHeight + 100);
		}

		attachFile(elem, input) {
			input.__elem__ = elem;
			input.click();
		}

		saveFile(filename, fileContent) {
			var link = document.createElement('a');
			link.download = filename;
			link.href = "data:text/plain;charset=utf-8;base64, " + fileContent;
			document.body.appendChild(link);
			link.click();
			document.body.removeChild(link);
		}

		selectionLength(elem) {
			if (!elem) return 0;
			var select = window.getSelection();
			var length = select.toString().length;
			if (length > 0) {
				var range = select.getRangeAt(0);
				if (range.startContainer == elem || range.endContainer == elem)
					return length;
				var ancestor = range.commonAncestorContainer;
				if (ancestor == elem) return length;
				while (ancestor.parentNode) {
					if (ancestor.parentNode == elem) return length;
					ancestor = ancestor.parentNode;
				}
			}
			return 0;
		}

		addTime(elem, message, sc) {
			this.addChatElement(elem, function () {
				var ielem = document.createElement('span');
				ielem.className = 'format-cont time';
				return Zorbo.formatText(ielem, message, sc ? sc : "gray");
			});
		}

		addJoined(elem, ujson, sc) {
			this.addChatElement(elem, function () {
				var u = JSON.parse(ujson);
				var ielem = document.createElement('span');
				ielem.className = 'format-cont';
				Zorbo.formatText(ielem, u.username + ' ', sc ? sc : 'green', null, 'name');
				return Zorbo.formatText(ielem, 'has joined the chatroom.', sc ? sc : "green");
			});
		}

		addParted(elem, ujson, sc) {
			this.addChatElement(elem, function () {
				var u = JSON.parse(ujson);
				var ielem = document.createElement('span');
				ielem.className = 'format-cont';
				Zorbo.formatText(ielem, u.username + ' ', sc ? sc : 'orange', null, 'name');
				return Zorbo.formatText(ielem, 'has left the chatroom.', sc ? sc : "orange");
			});
		}

		addPublic(elem, name, message, nc, tc) {
			this.addChatElement(elem, function () {
				var ielem = document.createElement('span');
				ielem.className = 'format-cont';
				Zorbo.formatText(ielem, name + '> ', nc ? nc : 'black', null, 'name');
				return Zorbo.formatText(ielem, message, tc ? tc : "blue");
			});
		}

		addEmote(elem, name, message, sc) {
			this.addChatElement(elem, function () {
				var ielem = document.createElement('span');
				ielem.className = 'format-cont';
				Zorbo.formatText(ielem, '* ' + name + ' ', sc ? sc : 'purple', null, 'name');
				return Zorbo.formatText(ielem, message, sc ? sc : 'purple');
			});
		}

		addPrivate(elem, name, message, nc, tc) {
			this.addChatElement(elem, function () {
				var ielem = document.createElement('span');
				ielem.className = 'format-cont';
				Zorbo.formatText(ielem, name + '> ', nc ? nc : 'black', null, 'name');
				return Zorbo.formatText(ielem, message, tc ? tc : "blue");
			});
		}

		addAnnounce(elem, message, sc) {
			this.addChatElement(elem, function () {
				var ielem = document.createElement('span');
				ielem.className = 'format-cont';
				return Zorbo.formatText(ielem, message, sc ? sc : "red");
			});
		}

		addImage(elem, name, source) {
			this.addAnnounce(elem, '--- From ' + name, "lightgray");

			var ielem = document.createElement('span');
			ielem.className = 'share-cont';

			var img = document.createElement('img');
			img.src = source;
			img.alt = 'Shared by ' + this.stripText(name);
			img.onload = function () { Zorbo.scrollToBottom(elem); };

			ielem.appendChild(img);
			elem.appendChild(ielem);

			ielem.__viewer__ = new Viewer(img, {
				movable: false,
				navbar: false,
				toolbar: false
			});
		}

		addImages(elem, name, sources) {
			if (Array.isArray(sources)) {
				this.addAnnounce(elem, '--- From ' + name, "lightgray");

				var sname = this.stripText(name);

				var ielem = document.createElement('span');
				ielem.className = 'share-cont gallery';

				var ul = document.createElement('ul');
				for (let i = 0; i < sources.length; i++) {
					var li = document.createElement('li');
					var img = document.createElement('img');
					img.src = sources[i];
					img.alt = 'Shared by ' + sname;
					img.onload = function () { Zorbo.scrollToBottom(elem); };
					li.appendChild(img);
					ul.appendChild(li);
				}

				ielem.appendChild(ul);
				elem.appendChild(ielem);

				ielem.__viewer__ = new Viewer(ul, {
					movable: false,
					toolbar: false
				});
			}
		}

		addYouTube(elem, name, code) {
			var ielem = document.createElement('div');
			ielem.className = "video-cont";
			var velem = document.createElement('video');
			velem.className = "video-js vjs-theme-forest";
			var voptions = {
				controls: true,
				responsive: true,
				fluid: true,
				enableDocumentPictureInPicture: true,
				techOrder: ["youtube"],
				sources: [{
					type: "video/youtube",
					src: "https://www.youtube.com/embed/" + code
				}],
				html5: {
					vhs: { overrideNative: false }
				},
				controlBar: {
					remainingTimeDisplay: { displayNegative: false }
				},
				youtube: {
					customVars: {
						enablejsapi: 1,
						origin: window.location.origin
					}
				}
			};
			ielem.title = 'Shared by ' + this.stripText(name);
			ielem.appendChild(velem);
			elem.appendChild(ielem);

			ielem.__video__ = new videojs(velem, voptions)
				.one("ready", function () { Zorbo.scrollToBottom(elem); });
		}

		addChatElement(elem, selector, delay) {
			if (elem) {
				elem.appendChild(selector());
				if (!delay)
					this.scrollToBottom(elem);
				else
					setTimeout(function () { Zorbo.scrollToBottom(elem) }, delay);
			}
		}

		onHashlinkClick(e, elem) {
			if (elem && elem.__channel__) {
				e.stopPropagation();
				e.preventDefault();
				Zorbo.app.invokeMethod('joinChannel', JSON.stringify(elem.__channel__));
			}
		}

		formatTopic(ielem, message) {
			var cont = document.createElement('span');
			cont.className = "format-cont";
			cont.appendChild(this.formatText(ielem, message, null, null, null, this.topicRegex));
			return cont;
		}

		formatText(ielem, message, startfg, startbg, baseClass, regexp) {
			let text = '';
			let b = false,
				i = false,
				u = false,
				fg = startfg ? startfg : 'black',
				bg = startbg ? startbg : 'transparent',
				last = 0,
				match = null,
				celem = null;
			if (message.length == 0) {
				return ielem;
			}
			regexp = regexp ? regexp : this.fullRegex;
			regexp.lastIndex = 0;
			while (match = regexp.exec(message)) {
				let mstr = match.toString();
				text = message.substr(last, match.index - last);
				if (text && text.length > 0) {
					celem = document.createElement('span');
					celem.className = this.getClass(b, i, u, baseClass);
					celem.style.color = fg;
					celem.style.backgroundColor = bg;
					celem.innerText = text;
					ielem.appendChild(celem);
				}
				last = match.index + mstr.length;
				switch (mstr.toLowerCase()) {
					// colors
					case '\u0003': {
						this.colorRegex.lastIndex = last;
						let cm = this.colorRegex.exec(message);
						if (cm && (cm.index == last)) {
							fg = cm.toString();
							last += fg.length;
							break;
						}
						if (message.length >= last + 2) {
							fg = this.toHtmlColor(parseInt(message.substr(last, 2)));
							last += 2;
						}
						break;
					}
					case '\u0005': {
						this.colorRegex.lastIndex = last;
						let cm = this.colorRegex.exec(message);
						if (cm && (cm.index == last)) {
							bg = cm.toString();
							last += bg.length;
							break;
						}
						if (message.length >= last + 2) {
							bg = this.toHtmlColor(parseInt(message.substr(last, 2)));
							last += 2;
						}
						break;
					}
					case '\u0006': b = !b; break;
					case '\u0007': u = !u; break;
					case '\u0009': i = !i; break;
					// links
					case 'www.':
						this.linkRegex.lastIndex = last;
						var match2 = this.linkRegex.exec(message);
						if (match2 && (match2.index == last)) {
							var aelem = document.createElement("a");
							var atext = match2.toString();
							aelem.className = this.getClass(b, i, u, baseClass);
							aelem.href = "https://" + mstr + atext;
							aelem.target = "_blank";
							aelem.innerText = aelem.href;
							ielem.appendChild(aelem);
							last += atext.length;
						} else {
							celem = document.createElement('span');
							celem.className = this.getClass(b, i, u, baseClass);
							celem.style.color = fg;
							celem.style.backgroundColor = bg;
							celem.innerText = mstr;
							ielem.appendChild(celem);
						}
						break;
					case 'ftp://':
					case 'ftps://':
					case 'http://':
					case 'https://':
						this.linkRegex.lastIndex = last;
						var match2 = this.linkRegex.exec(message);
						if (match2 && (match2.index == last)) {
							var aelem = document.createElement("a");
							var atext = match2.toString();
							aelem.className = this.getClass(b, i, u, baseClass);
							aelem.href = mstr + atext;
							aelem.target = "_blank";
							aelem.innerText = aelem.href;
							ielem.appendChild(aelem);
							last += atext.length;
						} else {
							celem = document.createElement('span');
							celem.className = this.getClass(b, i, u, baseClass);
							celem.style.color = fg;
							celem.style.backgroundColor = bg;
							celem.innerText = mstr;
							ielem.appendChild(celem);
						}
						break;
					//emotes
					default:
						celem = document.createElement('span');
						celem.className = this.getClass(b, i, u, baseClass) + ' emote';
						celem.style.color = fg;
						celem.style.backgroundColor = bg;
						let img = document.createElement('img');
						img.src = this.getEmoticon(mstr);
						img.alt = mstr;
						celem.appendChild(img);
						ielem.appendChild(celem);
						break;
				}
				regexp.lastIndex = last;
			}
			text = message.substr(last, message.length - last);
			if (text && text.length > 0) {
				celem = document.createElement('span');
				celem.className = this.getClass(b, i, u, baseClass);
				celem.style.color = fg;
				celem.style.backgroundColor = bg;
				celem.innerText = text;
				ielem.appendChild(celem);
			}
			return ielem;
		}

		stripText(message, regexp) {
			let text = '';
			let last = 0,
				match = null;
			if (!regexp)
				regexp = this.stripRegex;
			regexp.lastIndex = 0;
			while (match = regexp.exec(message)) {
				let mstr = match.toString();
				text += message.substr(last, match.index - last);
				last = match.index + mstr.length;
				switch (mstr) {
					case '\u0003':
					case '\u0005':
						this.colorRegex.lastIndex = last;
						let cm = this.colorRegex.exec(message);
						if (cm && (cm.index == last)) {
							last += cm.toString().length;
							break;
						}
						if (message.length >= last + 2) {
							last += 2;
						}
						break;
				}
				regexp.lastIndex = last;
			}
			return text + message.substr(last, message.length - last);
		}

		clickElement(elem) {
			if (elem) elem.click();
		}

		getValue(elem) {
			if (elem) {
				if (this.isInput(elem) &&
					this.selectionLength(elem) > 0)
					return window.getSelection().toString();
				return elem.value;
			}
			return null;
		}

		setValue(elem, value) {
			if (elem) {
				elem.value = value;
				if (this.isInput(elem))
					elem.dispatchEvent(new Event("input"));
				elem.dispatchEvent(new Event("change"));
			}
		}

		getInnerText(elem) {
			if (elem && elem.innerText)
				return elem.innerText;
			return "";
		}

		setInnerText(elem, value) {
			if (elem) elem.innerText = value ? value.toString() : "";
		}

		insertText(elem, value) {
			var start = elem.selectionStart;
			var length = this.selectionLength(elem);
			elem.focus();
			elem.setRangeText(value, start, start + length, "end");
			if (this.isInput(elem))
				elem.dispatchEvent(new Event("input"));
			elem.dispatchEvent(new Event("change"));
		}

		getClass(b, i, u, base) {
			var str = (base ? base : 'text') + ' ';
			if (b) str += 'bold ';
			if (i) str += 'italic ';
			if (u) str += 'uline ';
			return str.trimEnd();
		}

		toHtmlColor(num) {
			switch (num) {
				case 0: return "#FFFFFF";
				case 1: return "#000000";
				case 2: return "#000080";
				case 3: return "#008000";
				case 4: return "#FF0000";
				case 5: return "#800000";
				case 6: return "#800080";
				case 7: return "#FFA500";
				case 8: return "#FFFF00";
				case 9: return "#00FF00";
				case 10: return "#008080";
				case 11: return "#00FFFF";
				case 12: return "#0000FF";
				case 13: return "#FF00FF";
				case 14: return "#808080";
				case 15: return "#C0C0C0";
				default: return "";
			}
		}

		escapeRegExp(value) {
			return value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
		}

		getEmoticon(key) {
			key = key.toUpperCase();
			for (let i = 0; i < this.emotes.length; i++) {
				if (this.emotes[i][0] == key)
					return "_content/Zorbo.UI.Shared/" + this.emotes[i][1];
			}
			return null;
		}

		emoteRegExp() {
			let str = '';
			for (let i = 0; i < this.emotes.length; i++) {
				str += this.escapeRegExp(this.emotes[i][0]);
				if (i < (this.emotes.length - 1))
					str += '|';
			}
			return str;
		}

		isInput(elem) { 
			if (elem && (elem.nodeName == "INPUT" || elem.nodeName == "TEXTAREA"))
				return true;
			return false;
		}

		isDevice() {
			return (function (a) {
				return /(android|bb\d+|meego).+mobile|avantgo|bada\/|blackberry|blazer|compal|elaine|fennec|hiptop|iemobile|ip(hone|od)|iris|kindle|lge |maemo|midp|mmp|mobile.+firefox|netfront|opera m(ob|in)i|palm( os)?|phone|p(ixi|re)\/|plucker|pocket|psp|series(4|6)0|symbian|treo|up\.(browser|link)|vodafone|wap|windows ce|xda|xiino/i.test(a) || /1207|6310|6590|3gso|4thp|50[1-6]i|770s|802s|a wa|abac|ac(er|oo|s\-)|ai(ko|rn)|al(av|ca|co)|amoi|an(ex|ny|yw)|aptu|ar(ch|go)|as(te|us)|attw|au(di|\-m|r |s )|avan|be(ck|ll|nq)|bi(lb|rd)|bl(ac|az)|br(e|v)w|bumb|bw\-(n|u)|c55\/|capi|ccwa|cdm\-|cell|chtm|cldc|cmd\-|co(mp|nd)|craw|da(it|ll|ng)|dbte|dc\-s|devi|dica|dmob|do(c|p)o|ds(12|\-d)|el(49|ai)|em(l2|ul)|er(ic|k0)|esl8|ez([4-7]0|os|wa|ze)|fetc|fly(\-|_)|g1 u|g560|gene|gf\-5|g\-mo|go(\.w|od)|gr(ad|un)|haie|hcit|hd\-(m|p|t)|hei\-|hi(pt|ta)|hp( i|ip)|hs\-c|ht(c(\-| |_|a|g|p|s|t)|tp)|hu(aw|tc)|i\-(20|go|ma)|i230|iac( |\-|\/)|ibro|idea|ig01|ikom|im1k|inno|ipaq|iris|ja(t|v)a|jbro|jemu|jigs|kddi|keji|kgt( |\/)|klon|kpt |kwc\-|kyo(c|k)|le(no|xi)|lg( g|\/(k|l|u)|50|54|\-[a-w])|libw|lynx|m1\-w|m3ga|m50\/|ma(te|ui|xo)|mc(01|21|ca)|m\-cr|me(rc|ri)|mi(o8|oa|ts)|mmef|mo(01|02|bi|de|do|t(\-| |o|v)|zz)|mt(50|p1|v )|mwbp|mywa|n10[0-2]|n20[2-3]|n30(0|2)|n50(0|2|5)|n7(0(0|1)|10)|ne((c|m)\-|on|tf|wf|wg|wt)|nok(6|i)|nzph|o2im|op(ti|wv)|oran|owg1|p800|pan(a|d|t)|pdxg|pg(13|\-([1-8]|c))|phil|pire|pl(ay|uc)|pn\-2|po(ck|rt|se)|prox|psio|pt\-g|qa\-a|qc(07|12|21|32|60|\-[2-7]|i\-)|qtek|r380|r600|raks|rim9|ro(ve|zo)|s55\/|sa(ge|ma|mm|ms|ny|va)|sc(01|h\-|oo|p\-)|sdk\/|se(c(\-|0|1)|47|mc|nd|ri)|sgh\-|shar|sie(\-|m)|sk\-0|sl(45|id)|sm(al|ar|b3|it|t5)|so(ft|ny)|sp(01|h\-|v\-|v )|sy(01|mb)|t2(18|50)|t6(00|10|18)|ta(gt|lk)|tcl\-|tdg\-|tel(i|m)|tim\-|t\-mo|to(pl|sh)|ts(70|m\-|m3|m5)|tx\-9|up(\.b|g1|si)|utst|v400|v750|veri|vi(rg|te)|vk(40|5[0-3]|\-v)|vm40|voda|vulc|vx(52|53|60|61|70|80|81|83|85|98)|w3c(\-| )|webc|whit|wi(g |nc|nw)|wmlb|wonu|x700|yas\-|your|zeto|zte\-/i.test(a.substr(0, 4));
			})(navigator.userAgent || window.opera);
		}

		emotes = [
			[":)", "img/emotes/smile.gif"],
			[":-)", "img/emotes/smile.gif"],
			[":D", "img/emotes/grin.gif"],
			[":-D", "img/emotes/grin.gif"],
			[";)", "img/emotes/wink.gif"],
			[";-)", "img/emotes/wink.gif"],
			[":O", "img/emotes/omg.gif"],
			[":-O", "img/emotes/omg.gif"],
			[":P", "img/emotes/tongue.gif"],
			[":-P", "img/emotes/tongue.gif"],
			["(H)", "img/emotes/shades.gif"],
			[":@", "img/emotes/angry.gif"],
			[":$", "img/emotes/blush.gif"],
			[":-$", "img/emotes/blush.gif"],
			[":S", "img/emotes/confused.gif"],
			[":-S", "img/emotes/confused.gif"],
			[":(", "img/emotes/sad.gif"],
			[":-(", "img/emotes/sad.gif"],
			[":'(", "img/emotes/cry.gif"],
			[":|", "img/emotes/what.gif"],
			[":-|", "img/emotes/what.gif"],
			[":#", "img/emotes/sealed.gif"],
			[":-#", "img/emotes/sealed.gif"],
			["8O|", "img/emotes/snarl.gif"],
			["8-|", "img/emotes/nerd.gif"],
			["^O)", "img/emotes/sarcastic.gif"],
			[":-*", "img/emotes/secret.gif"],
			[":^)", "img/emotes/idk.gif"],
			["*-)", "img/emotes/think.gif"],
			["+O(", "img/emotes/puke.gif"],
			["<O)", "img/emotes/party.gif"],
			["8-)", "img/emotes/eyeroll.gif"],
			["|-)", "img/emotes/tired.gif"],
			["(6)", "img/emotes/devil.gif"],
			["(A)", "img/emotes/angel.gif"],
			["(L)", "img/emotes/heart.gif"],
			["(U)", "img/emotes/broken.gif"],
			["(M)", "img/emotes/messenger.gif"],
			["(@)", "img/emotes/cat.gif"],
			["(&)", "img/emotes/dog.gif"],
			["(S)", "img/emotes/moon.gif"],
			["(*)", "img/emotes/star.gif"],
			["(~)", "img/emotes/film.gif"],
			["(E)", "img/emotes/envelope.gif"],
			["(8)", "img/emotes/note.gif"],
			["(F)", "img/emotes/rose.gif"],
			["(W)", "img/emotes/wilted.gif"],
			["(O)", "img/emotes/clock.gif"],
			["(K)", "img/emotes/kiss.gif"],
			["(G)", "img/emotes/present.gif"],
			["(^)", "img/emotes/cake.gif"],
			["(P)", "img/emotes/camera.gif"],
			["(I)", "img/emotes/lightbulb.gif"],
			["(C)", "img/emotes/coffee.gif"],
			["(T)", "img/emotes/phone.gif"],
			["({)", "img/emotes/guy_hug.gif"],
			["(})", "img/emotes/girl_hug.gif"],
			["(B)", "img/emotes/beer.gif"],
			["(D)", "img/emotes/martini.gif"],
			["(Z)", "img/emotes/guy.gif"],
			["(X)", "img/emotes/girl.gif"],
			["(Y)", "img/emotes/thumbs_up.gif"],
			["(N)", "img/emotes/thumbs_down.gif"],
			[":[", "img/emotes/bat.gif"],
			[":-[", "img/emotes/bat.gif"],
			["(MO)", "img/emotes/coins.gif"],
			["(BAH)", "img/emotes/sheep.gif"],
			["(ST)", "img/emotes/rain.gif"],
			["(LI)", "img/emotes/storm.gif"],
			["(SN)", "img/emotes/snail.gif"],
			["(PL)", "img/emotes/dishes.gif"],
			["(||)", "img/emotes/chopsticks.gif"],
			["(PI)", "img/emotes/pizza.gif"],
			["(SO)", "img/emotes/soccer.gif"],
			["(AU)", "img/emotes/car.gif"],
			["(AP)", "img/emotes/airplane.gif"],
			["(UM)", "img/emotes/umbrella.gif"],
			["(IP)", "img/emotes/paradise.gif"],
			["(CO)", "img/emotes/computer.gif"],
			["(MP)", "img/emotes/cellphone.gif"],
		];
	}
	window.Zorbo = new ZorboApp();
})();