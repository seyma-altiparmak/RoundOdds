% ONY projesindeki Logistic Regresyon modelini (Newton cozumu) uygulamaya aktarir.
% Cikti: src\RoundOdds\Assets\model.json (agirliklar + standartlastirma)
%        tests\parity.csv (test kumesindeki her an: CSV satiri, raunt, MATLAB olasiligi)
% Calistir (repo kokunden): matlab -batch "run('tools/export_model.m')"
% ONY proje klasoru: ONY_PROJE ortam degiskeni; yoksa repo ile ayni dizindeki 'ONY_Proje' klasoru
kok = fileparts(fileparts(mfilename('fullpath')));
proje = getenv('ONY_PROJE');
if isempty(proje), proje = fullfile(fileparts(kok), 'ONY_Proje'); end
addpath(proje);
L = load(fullfile(proje, 'sonuclar.mat'), 'xs', 'ort', 'sap', 'S');
csv = fullfile(proje, 'veri', 'csgo_round_snapshots.csv');

[T, y, raunt, adlar] = veri_hazirla(csv);
assert(isequal(adlar, L.S.adlar), 'ozellik adlari sonuclar.mat ile ayni degil');
[~, ~, iT] = raunt_bol(raunt, [0.6 0.2 0.2], 515);

p = 1 ./ (1 + exp(-([ones(size(T,1),1) (T - L.ort) ./ L.sap] * L.xs)));
dog = mean((p(iT) >= 0.5) == y(iT));
fprintf('test dogrulugu (yeniden hesap): %.4f\n', dog);

% ham CSV'de hangi satirlar: veri_hazirla kalan sure > 115 olanlari atar
tab = readtable(csv, 'TextType', 'char');
ham = find(~(tab.time_left > 115));
assert(numel(ham) == size(T,1));

M = struct();
M.name = 'RoundOdds logistic v1';
M.source = 'CENG515 project, CSGO dataset (OpenML 43430), Newton solution, round-based 60/20/20 split, seed 515';
M.test_accuracy = dog;
M.features = adlar;
M.mean = L.ort;
M.std = L.sap;
M.intercept = L.xs(1);
M.weights = L.xs(2:end)';
M.reference_map = 'de_inferno';
M.max_time_left = 115;
fid = fopen(fullfile(kok, 'src', 'RoundOdds', 'Assets', 'model.json'), 'w', 'n', 'UTF-8');
fprintf(fid, '%s', jsonencode(M, 'PrettyPrint', true));
fclose(fid);

fid = fopen(fullfile(kok, 'tests', 'parity.csv'), 'w');
fprintf(fid, 'csv_row,round,y,p\n');
for k = iT'
    fprintf(fid, '%d,%d,%d,%.15g\n', ham(k), raunt(k), y(k), p(k));
end
fclose(fid);
fprintf('yazildi: %d test ani\n', numel(iT));
