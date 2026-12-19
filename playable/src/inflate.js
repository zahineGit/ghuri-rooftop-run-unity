// Small raw-DEFLATE decoder (RFC 1951), used to unpack the compressed ad bundle in the HTML.
// No outside library: some ad networks reject extra requests, and this keeps the boot code tiny.
// inflate(bytes, outputLength) -> Uint8Array
var inflate = (function () {
  var LB = [3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258];
  var LE = [0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0];
  var DB = [1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577];
  var DE = [0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13];
  var CL = [16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15];

  // canonical Huffman table: [count of codes per length, symbols sorted by code]
  function build(lens, off, num) {
    var cnt = new Uint16Array(16), offs = new Uint16Array(16), sym = new Uint16Array(num), i;
    for (i = 0; i < num; i++) cnt[lens[off + i]]++;
    cnt[0] = 0;
    for (i = 1; i < 16; i++) offs[i] = offs[i - 1] + cnt[i - 1];
    for (i = 0; i < num; i++) if (lens[off + i]) sym[offs[lens[off + i]]++] = i;
    return [cnt, sym];
  }
  var fl = new Uint8Array(288), i;
  for (i = 0; i < 288; i++) fl[i] = i < 144 ? 8 : i < 256 ? 9 : i < 280 ? 7 : 8;
  var FIXL = build(fl, 0, 288), FIXD = build(new Uint8Array(30).fill(5), 0, 30);

  return function (s, n) {
    var o = new Uint8Array(n), p = 0, b = 0, c = 0, q = 0, last, type;
    function bits(k) {
      while (c < k) { b |= s[p++] << c; c += 8; }
      var v = b & ((1 << k) - 1);
      b >>>= k; c -= k;
      return v;
    }
    function dec(t) {
      var cnt = t[0], sym = t[1], code = 0, first = 0, idx = 0, len, k;
      for (len = 1; len < 16; len++) {
        code |= bits(1);
        k = cnt[len];
        if (code - first < k) return sym[idx + code - first];
        idx += k; first += k; first <<= 1; code <<= 1;
      }
      throw new Error('bad deflate data');
    }
    do {
      last = bits(1); type = bits(2);
      if (type === 0) {
        b = 0; c = 0;                                  // stored block: skip to the byte boundary
        var len = s[p] | (s[p + 1] << 8); p += 4;
        o.set(s.subarray(p, p + len), q); q += len; p += len;
      } else {
        var lt, dt;
        if (type === 1) { lt = FIXL; dt = FIXD; }
        else {
          var hl = bits(5) + 257, hd = bits(5) + 1, hc = bits(4) + 4, cl = new Uint8Array(19), j;
          for (j = 0; j < hc; j++) cl[CL[j]] = bits(3);
          var ct = build(cl, 0, 19), lens = new Uint8Array(hl + hd);
          for (j = 0; j < hl + hd;) {
            var sy = dec(ct);
            if (sy < 16) lens[j++] = sy;
            else {
              var rep, v = 0;
              if (sy === 16) { v = lens[j - 1]; rep = 3 + bits(2); }
              else if (sy === 17) rep = 3 + bits(3);
              else rep = 11 + bits(7);
              while (rep--) lens[j++] = v;
            }
          }
          lt = build(lens, 0, hl); dt = build(lens, hl, hd);
        }
        for (;;) {
          var x = dec(lt);
          if (x < 256) o[q++] = x;
          else if (x === 256) break;
          else {
            x -= 257;
            var l = LB[x] + bits(LE[x]), ds = dec(dt), d = DB[ds] + bits(DE[ds]);
            for (var m = 0; m < l; m++, q++) o[q] = o[q - d];
          }
        }
      }
    } while (!last);
    return o;
  };
})();
