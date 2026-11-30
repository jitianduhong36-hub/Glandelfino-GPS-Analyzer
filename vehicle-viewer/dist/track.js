// Split at missing or out-of-order observations so a gap is never drawn as travel.
export function trackSegments(rows) {
  const intervals=[];
  for(let i=1;i<rows.length;i++) {
    const dt=rows[i][0]-rows[i-1][0];
    if(dt>0) intervals.push(dt);
  }
  intervals.sort((a,b)=>a-b);
  const maxGap=Math.max(1000,3*(intervals[Math.floor(intervals.length/2)]||0));
  const out=[]; let segment=[];
  for(const row of rows) {
    if(segment.length && (row[0]<=segment.at(-1)[0] || row[0]-segment.at(-1)[0]>maxGap)) {
      if(segment.length>1) out.push(segment);
      segment=[];
    }
    segment.push(row);
  }
  if(segment.length>1) out.push(segment);
  return out;
}

export function trajectoryKml(rows) {
  const lines=trackSegments(rows).map(segment =>
    '<LineString><tessellate>1</tessellate><altitudeMode>clampToGround</altitudeMode><coordinates>'+
    segment.map(r=>r[2]+','+r[1]+',0').join(' ')+'</coordinates></LineString>').join('');
  return '<?xml version="1.0" encoding="UTF-8"?><kml xmlns="http://www.opengis.net/kml/2.2"><Document><name>Trajectory</name><Style id="track"><LineStyle><color>ff00aaff</color><width>3</width></LineStyle></Style><Placemark><name>Trajectory</name><styleUrl>#track</styleUrl><MultiGeometry>'+lines+'</MultiGeometry></Placemark></Document></kml>';
}
