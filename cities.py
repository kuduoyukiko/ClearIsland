import glob,json,zipfile,re,struct
z=zipfile.ZipFile(glob.glob('data-tools/*whl')[0])
d=json.loads(z.read('geonamescache/data/cities15000.json'))
with open('cities.bin','wb') as f:
 for v in d.values():
  names=[s for s in v['alternatenames'] if re.fullmatch('[一-龥]{2,12}',s)]
  name=next((s[:-1] for s in names if s.endswith('市') and len(s)>2 and s[:-1] in names),names[0] if names else v['name'])
  b=name.encode()
  if len(b)<128:f.write(struct.pack('<ffiB',v['latitude'],v['longitude'],v['population'],len(b))+b)
