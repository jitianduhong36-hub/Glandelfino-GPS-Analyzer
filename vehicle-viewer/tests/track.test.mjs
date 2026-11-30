import {test} from 'node:test';
import assert from 'node:assert/strict';
import {trackSegments,trajectoryKml} from '../dist/track.js';
test('KML uses lines, keeps coordinates, and does not bridge gaps',()=>{
  const rows=[[0,35,139],[100,35.1,139.1],[200,35.2,139.2],[10000,36,140],[10100,36.1,140.1]];
  assert.deepEqual(trackSegments(rows).map(s=>s.length),[3,2]);
  const kml=trajectoryKml(rows);
  assert.equal((kml.match(/<LineString>/g)||[]).length,2);
  assert.equal((kml.match(/<Placemark>/g)||[]).length,1);
  assert.ok(!kml.includes('<Point>'));
  assert.ok(kml.includes('139,35,0 139.1,35.1,0'));
});
test('isolated observations do not become pins',()=>{
  assert.equal(trackSegments([[0,35,139],[10000,36,140],[10001,36.1,140.1]]).length,1);
});
