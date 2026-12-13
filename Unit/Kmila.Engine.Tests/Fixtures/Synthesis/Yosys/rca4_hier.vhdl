-- v3.2.7 L5 (own design, MIT): a 4-bit ripple-carry adder of full adders, each of two half adders, the stages in a
-- for generate with the carries as parts of one vector (c(i) in, c(i + 1) out). yosys flattens before abc: each
-- full adder is two 3-input LUTs (sum and carry), not the five gates of its half adders.
library ieee; use ieee.std_logic_1164.all;
entity rca_ha is port (a, b : in std_logic; s, c : out std_logic); end;
architecture rtl of rca_ha is begin s <= a xor b; c <= a and b; end;

library ieee; use ieee.std_logic_1164.all;
entity rca_fa is port (a, b, ci : in std_logic; s, co : out std_logic); end;
architecture str of rca_fa is
  signal s1, c1, c2 : std_logic;
begin
  h1 : entity work.rca_ha port map (a, b, s1, c1);
  h2 : entity work.rca_ha port map (s1, ci, s, c2);
  co <= c1 or c2;
end;

library ieee; use ieee.std_logic_1164.all;
entity rca4_hier is port (a, b : in std_logic_vector(3 downto 0); ci : in std_logic;
                          s : out std_logic_vector(3 downto 0); co : out std_logic); end;
architecture str of rca4_hier is
  signal c : std_logic_vector(4 downto 0);
begin
  c(0) <= ci;
  stages : for i in 0 to 3 generate
    fa : entity work.rca_fa port map (a => a(i), b => b(i), ci => c(i), s => s(i), co => c(i + 1));
  end generate;
  co <= c(4);
end;
