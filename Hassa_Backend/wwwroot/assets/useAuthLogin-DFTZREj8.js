import{c as a,b as i,y as e}from"./index-Bh-HAk0I.js";import{u}from"./FormField-BHASF_M4.js";import{a as r}from"./axios-Bb79i32Y.js";/**
 * @license lucide-react v0.400.0 - ISC
 *
 * This source code is licensed under the ISC license.
 * See the LICENSE file in the root directory of this source tree.
 */const l=a("LogIn",[["path",{d:"M15 3h4a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2h-4",key:"u53s6r"}],["polyline",{points:"10 17 15 12 10 7",key:"1ail0h"}],["line",{x1:"15",x2:"3",y1:"12",y2:"12",key:"v6grx8"}]]);function c(t,s){var o,n;return((n=(o=t==null?void 0:t.response)==null?void 0:o.data)==null?void 0:n.message)||(t==null?void 0:t.message)||s}function y(){const t=i(o=>o.login),s=u({mutationFn:o=>r.post("/api/Auth/login",o),onSuccess:o=>{t(o),e.success("تم تسجيل الدخول بنجاح")},onError:o=>{e.error(c(o,"فشل تسجيل الدخول"))}});return{login:s.mutate,loginAsync:s.mutateAsync,isLoading:s.isPending,isError:s.isError,isSuccess:s.isSuccess,data:s.data,error:s.error,reset:s.reset}}export{l as L,y as u};
