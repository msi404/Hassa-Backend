import{c as r}from"./index-Bh-HAk0I.js";import{a}from"./axios-Bb79i32Y.js";/**
 * @license lucide-react v0.400.0 - ISC
 *
 * This source code is licensed under the ISC license.
 * See the LICENSE file in the root directory of this source tree.
 */const f=r("LoaderCircle",[["path",{d:"M21 12a9 9 0 1 1-6.219-8.56",key:"13zald"}]]);/**
 * @license lucide-react v0.400.0 - ISC
 *
 * This source code is licensed under the ISC license.
 * See the LICENSE file in the root directory of this source tree.
 */const u=r("Upload",[["path",{d:"M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4",key:"ih7n3h"}],["polyline",{points:"17 8 12 3 7 8",key:"t8dd8p"}],["line",{x1:"12",x2:"12",y1:"3",y2:"15",key:"widbto"}]]);/**
 * @license lucide-react v0.400.0 - ISC
 *
 * This source code is licensed under the ISC license.
 * See the LICENSE file in the root directory of this source tree.
 */const l=r("X",[["path",{d:"M18 6 6 18",key:"1bl5f8"}],["path",{d:"m6 6 12 12",key:"d8bk6v"}]]);function i(t){if(typeof t=="string"){const e=t.trim().replace(/^"|"$/g,"");return e&&e!=="null"&&e!=="undefined"?e:null}if(!t||typeof t!="object")return null;const n=t.data??t.path??t.fileName??t.filePath??t.url;return typeof n=="string"?i(n):null}async function d(t){if(!t)throw new Error("لم يتم تحديد ملف");const n=new FormData;n.append("file",t);const e=await a.post("/api/Attachments/Image",n),o=i(e);if(!o)throw new Error("فشل في الحصول على اسم الملف من الخادم");return o}export{f as L,u as U,l as X,d as u};
