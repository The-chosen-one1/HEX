# lauf.sh groesse samples namen...  (2 Prozesse nebeneinander)
B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; G=$1; P=$2; shift 2; A=(); C=(); i=0; for n in "$@"; do if [ $((i%2)) = 0 ]; then A+=($n); else C+=($n); fi; i=$((i+1)); done
J(){ local IFS=,; echo "$*"; }
"$B" -b -P maske.py -- $G $P $(J "${A[@]}") > l1.txt 2>&1 & p=$!; [ ${#C[@]} -gt 0 ] && "$B" -b -P maske.py -- $G $P $(J "${C[@]}") > l2.txt 2>&1; wait $p
grep -h "Error\|line " l1.txt l2.txt | grep -v Deprec; grep -hc FERTIG l1.txt l2.txt
