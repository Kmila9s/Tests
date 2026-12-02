library ieee; use ieee.std_logic_1164.all; use ieee.numeric_std.all;
entity c22 is end;
architecture a of c22 is
  constant N : integer := 4;
  signal c : integer range 0 to 2**N-1 := 2**N-1;
  signal m : integer := 0;
begin
  m <= c;
end;
