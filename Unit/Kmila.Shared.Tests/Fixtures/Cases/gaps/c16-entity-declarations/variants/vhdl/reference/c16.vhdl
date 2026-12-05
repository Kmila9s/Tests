library ieee; use ieee.std_logic_1164.all;
entity c16tb is
  constant K : std_logic := '1';
begin
  assert K = '1' report "K is not 1" severity error;
end;
architecture a of c16tb is
  signal a, y : std_logic := '0';
begin
  y <= a xor K;
  process begin wait for 1 ns; a <= '1'; wait; end process;
end;
